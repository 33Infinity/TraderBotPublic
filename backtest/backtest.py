#!/usr/bin/env python3
"""
Forex 1-minute scalp-strategy backtest / search harness.

Goal: run a VARIETY of scalping strategies across ALL symbols for a given day,
emulating a bot that starts flat at the day's open. Re-run across many days and
the per-day results accumulate so you can rank strategies by *consistency* and
pick the one to implement in the live bot.

Input CSV (OANDA 1-min candles), columns:
    RowId, DateTimeInsert, Exchange, Symbol, DateTimeOpen, DateTimeClose,
    Opening, Closing, Low, High, Volume, Bid, Ask, NumberOfTrades,
    TakerBuyBaseAssetVolume
(UTF-8 BOM tolerated. Data may not be perfectly time-sorted; we sort per symbol.)

Fill model (honest scalp P&L — the spread IS the game):
    * LONG  enters at ASK, exits at BID
    * SHORT enters at BID, exits at ASK
    * Entry decisions are made on a bar's CLOSE and FILLED on the NEXT bar
      (no look-ahead). Stop-loss / take-profit are resting orders checked
      intrabar against the candle High/Low and fill at their level.
    * One position at a time per (symbol, strategy). Flattened at end of day.

Outputs (to --out dir):
    trades_<day>.csv     every trade: symbol, strategy, direction, entry/exit
                         time + price (buy price vs sell price), pips, pnl
    summary_<day>.csv    per (strategy, symbol) and per-strategy-ALL aggregates
    strategy_daily.csv   APPENDED one row per (strategy, day) — the cross-day
                         ledger you rank for consistency (see --rank)

Usage:
    python backtest.py                    # every day in data_1min/
    python backtest.py --csv candles.csv --stop-pips 8 --target-pips 12 --units 10000
    python backtest.py --rank            # rank strategies across all accumulated days
"""
from __future__ import annotations

import argparse
import glob
import os
from dataclasses import dataclass, field

import numpy as np
import pandas as pd


# ----------------------------------------------------------------------------
# Config
# ----------------------------------------------------------------------------
@dataclass
class Config:
    csv: str
    out: str
    day: str | None          # 'YYYY-MM-DD' to restrict; None = every day in file
    units: float             # position size in base units (P&L scales linearly)
    stop_pips: float | None  # global stop-loss in pips (None = signal exits only)
    target_pips: float | None
    min_hold: int = 0        # min bars held before a SIGNAL exit is allowed (stops/targets still fire)
    cooldown: int = 0        # bars to wait after a close before a new entry
    max_spread_pips: float | None = None  # skip an entry when the bar's spread exceeds this
    trail_pips: float | None = None  # trailing stop: exit when price retraces this many pips
                                     # from the best point reached (lets winners run)
    assumed_spread_pips: float | None = None  # if set, price fills at mid ± this/2 instead of the
                                              # data's bid/ask (what-if tighter execution). The REAL
                                              # spread still drives the max_spread_pips filter.
    timeframe: int = 1       # resample the 1-min candles to this many minutes before running
                             # (e.g. 5 = 5-min bars → ~5× fewer trades → ~5× less spread paid)
    strategy_set: str = "simple"   # 'simple' | 'confluence' | 'all'
    continuous: bool = False  # process the whole period as ONE series per pair (carry
                              # positions across days) instead of resetting flat each day.
                              # Required for higher timeframes / swing holds.
    flat_gap_hours: float | None = None  # in continuous mode, force-flat (and block carrying
                                         # a position) whenever the gap to the next bar exceeds
                                         # this many hours — i.e. flatten over weekends. None = hold through.
    flatten_eod: bool = True
    # --- volatility-scaled risk: distances as multiples of the ATR at the candle on
    # which the entry was decided, instead of fixed pips. Each replaces its *_pips twin.
    stop_atr: float | None = None
    target_atr: float | None = None
    trail_atr: float | None = None
    atr_period: int = 14
    risk_per_trade: float | None = None  # size every trade so that its stop distance loses this
                                         # much (same $ convention as `units`); needs a stop
    # --- fill realism (all off by default, so older results are unchanged)
    gap_fills: bool = False         # a candle that OPENS beyond a stop or target fills at the
                                    # open, not at the level (stops slip, targets improve)
    quote_side_exits: bool = False  # test stops/targets/trails against the side a close would
                                    # trade on (bid for longs, ask for shorts), using the
                                    # candle's closing half-spread, instead of mid prices
    no_entry_before_gap: bool = False  # do not open a position on the last candle before a
                                       # flat_gap_hours gap (it would be carried across it)
    entry_hours: tuple[int, int] | None = None  # only enter on candles opening in [start, end)
                                                # hours UTC; start > end wraps past midnight


PIP_JPY = 0.01
PIP_DEFAULT = 0.0001


def pip_size(symbol: str) -> float:
    return PIP_JPY if symbol.upper().endswith("_JPY") else PIP_DEFAULT


# ----------------------------------------------------------------------------
# Indicator helpers (all operate on a bar-indexed frame)
# ----------------------------------------------------------------------------
def ema(s: pd.Series, n: int) -> pd.Series:
    return s.ewm(span=n, adjust=False).mean()


def sma(s: pd.Series, n: int) -> pd.Series:
    return s.rolling(n).mean()


def rsi(s: pd.Series, n: int = 14) -> pd.Series:
    delta = s.diff()
    gain = delta.clip(lower=0.0)
    loss = -delta.clip(upper=0.0)
    avg_gain = gain.ewm(alpha=1 / n, adjust=False).mean()
    avg_loss = loss.ewm(alpha=1 / n, adjust=False).mean()
    rs = avg_gain / avg_loss.replace(0.0, np.nan)
    return (100 - 100 / (1 + rs)).fillna(50.0)


def atr(df: pd.DataFrame, n: int = 14) -> pd.Series:
    h, l, c = df["High"], df["Low"], df["Closing"]
    prev_c = c.shift(1)
    tr = pd.concat([(h - l), (h - prev_c).abs(), (l - prev_c).abs()], axis=1).max(axis=1)
    return tr.ewm(alpha=1 / n, adjust=False).mean()


def macd(s: pd.Series, fast=12, slow=26, signal=9):
    line = ema(s, fast) - ema(s, slow)
    sig = ema(line, signal)
    return line, sig


def stoch_k(df: pd.DataFrame, n=14):
    ll = df["Low"].rolling(n).min()
    hh = df["High"].rolling(n).max()
    return 100 * (df["Closing"] - ll) / (hh - ll).replace(0.0, np.nan)


def vwap_session(df: pd.DataFrame) -> pd.Series:
    tp = (df["High"] + df["Low"] + df["Closing"]) / 3
    vol = df["Volume"].replace(0.0, np.nan)
    cum_v = vol.cumsum()
    cum_pv = (tp * vol).cumsum()
    return cum_pv / cum_v


def adx(df: pd.DataFrame, n: int = 14) -> pd.Series:
    """Average Directional Index — measures TREND STRENGTH (not direction).
    >25 usually means a real trend is underway; <20 means chop. Used as a
    confluence filter so trend strategies only fire when a trend actually exists."""
    h, l, c = df["High"], df["Low"], df["Closing"]
    up, down = h.diff(), -l.diff()
    plus_dm = pd.Series(np.where((up > down) & (up > 0), up, 0.0), index=df.index)
    minus_dm = pd.Series(np.where((down > up) & (down > 0), down, 0.0), index=df.index)
    tr = pd.concat([(h - l), (h - c.shift()).abs(), (l - c.shift()).abs()], axis=1).max(axis=1)
    atr_ = tr.ewm(alpha=1 / n, adjust=False).mean().replace(0.0, np.nan)
    plus_di = 100 * plus_dm.ewm(alpha=1 / n, adjust=False).mean() / atr_
    minus_di = 100 * minus_dm.ewm(alpha=1 / n, adjust=False).mean() / atr_
    dx = 100 * (plus_di - minus_di).abs() / (plus_di + minus_di).replace(0.0, np.nan)
    return dx.ewm(alpha=1 / n, adjust=False).mean().fillna(0.0)


def vol_ratio(df: pd.DataFrame, n: int = 20) -> pd.Series:
    """Current volume vs its rolling average — >1 means above-average activity,
    used to confirm breakouts (a breakout on rising volume is more trustworthy)."""
    v = df["Volume"].astype(float)
    return v / v.rolling(n).mean().replace(0.0, np.nan)


# ----------------------------------------------------------------------------
# Strategies
#
# Each strategy is a function df -> desired-position Series (index-aligned):
#   +1 = want to be long, -1 = want to be short, 0 = want to be flat.
# The execution engine turns changes in the desired state into trades (next-bar
# fills, spread-aware) and overlays the global stop/target. Adding a strategy =
# add one function and register it in STRATEGIES. "The more the better."
# ----------------------------------------------------------------------------
def _cross_state(fast: pd.Series, slow: pd.Series) -> pd.Series:
    """Stop-and-reverse trend state: long while fast>slow, short while fast<slow."""
    return np.sign(fast - slow).fillna(0.0)


def s_ema_cross(df, f=9, s=21):
    return _cross_state(ema(df["Closing"], f), ema(df["Closing"], s))


def s_ema_cross_fast(df):
    return _cross_state(ema(df["Closing"], 5), ema(df["Closing"], 13))


def s_ema_cross_slow(df):
    return _cross_state(ema(df["Closing"], 20), ema(df["Closing"], 50))


def s_sma_price(df, n=20):
    """Long while price above its SMA, short while below (trend follow)."""
    return _cross_state(df["Closing"], sma(df["Closing"], n))


def s_macd(df):
    line, sig = macd(df["Closing"])
    return _cross_state(line, sig)


def s_rsi_reversion(df, n=14, lo=30, hi=70, mid=50):
    """Fade extremes: go long when oversold, hold until RSI reverts to mid; symmetric short."""
    r = rsi(df["Closing"], n)
    state = pd.Series(0.0, index=df.index)
    pos = 0.0
    out = []
    for v in r:
        if pos == 0:
            if v < lo:
                pos = 1.0
            elif v > hi:
                pos = -1.0
        elif pos == 1 and v >= mid:
            pos = 0.0
        elif pos == -1 and v <= mid:
            pos = 0.0
        out.append(pos)
    state[:] = out
    return state


def s_rsi_trend(df, n=14):
    """Momentum: long while RSI>50, short while RSI<50."""
    r = rsi(df["Closing"], n)
    return np.sign(r - 50).fillna(0.0)


def s_stoch_reversion(df, n=14, lo=20, hi=80, mid=50):
    k = stoch_k(df, n)
    state = pd.Series(0.0, index=df.index)
    pos, out = 0.0, []
    for v in k:
        if np.isnan(v):
            out.append(pos); continue
        if pos == 0:
            if v < lo: pos = 1.0
            elif v > hi: pos = -1.0
        elif pos == 1 and v >= mid: pos = 0.0
        elif pos == -1 and v <= mid: pos = 0.0
        out.append(pos)
    state[:] = out
    return state


def s_bollinger_reversion(df, n=20, k=2.0):
    """Fade band touches back to the mean."""
    mid = sma(df["Closing"], n)
    sd = df["Closing"].rolling(n).std()
    upper, lower = mid + k * sd, mid - k * sd
    c = df["Closing"]
    state = pd.Series(0.0, index=df.index)
    pos, out = 0.0, []
    for i in range(len(df)):
        m, u, lo_, px = mid.iat[i], upper.iat[i], lower.iat[i], c.iat[i]
        if np.isnan(m):
            out.append(pos); continue
        if pos == 0:
            if px < lo_: pos = 1.0
            elif px > u: pos = -1.0
        elif pos == 1 and px >= m: pos = 0.0
        elif pos == -1 and px <= m: pos = 0.0
        out.append(pos)
    state[:] = out
    return state


def s_bollinger_breakout(df, n=20, k=2.0):
    """Momentum: ride closes that break outside the bands."""
    mid = sma(df["Closing"], n)
    sd = df["Closing"].rolling(n).std()
    upper, lower = mid + k * sd, mid - k * sd
    c = df["Closing"]
    st = pd.Series(0.0, index=df.index)
    st[c > upper] = 1.0
    st[c < lower] = -1.0
    return st.where(~mid.isna(), 0.0)


def s_donchian_breakout(df, n=20):
    """Break of the prior-N-bar high/low (classic breakout scalp)."""
    hh = df["High"].rolling(n).max().shift(1)
    ll = df["Low"].rolling(n).min().shift(1)
    c = df["Closing"]
    st = pd.Series(0.0, index=df.index)
    st[c > hh] = 1.0
    st[c < ll] = -1.0
    return st.where(~(hh.isna() | ll.isna()), 0.0)


def s_zscore_reversion(df, n=20, z=2.0):
    m = sma(df["Closing"], n)
    sd = df["Closing"].rolling(n).std().replace(0.0, np.nan)
    zs = (df["Closing"] - m) / sd
    state = pd.Series(0.0, index=df.index)
    pos, out = 0.0, []
    for v in zs:
        if np.isnan(v):
            out.append(pos); continue
        if pos == 0:
            if v < -z: pos = 1.0
            elif v > z: pos = -1.0
        elif pos == 1 and v >= 0: pos = 0.0
        elif pos == -1 and v <= 0: pos = 0.0
        out.append(pos)
    state[:] = out
    return state


def s_momentum_roc(df, n=10):
    """Sign of N-bar rate of change."""
    roc = df["Closing"].pct_change(n)
    return np.sign(roc).fillna(0.0)


def s_keltner_reversion(df, n=20, mult=1.5):
    mid = ema(df["Closing"], n)
    band = atr(df, n) * mult
    upper, lower = mid + band, mid - band
    c = df["Closing"]
    state = pd.Series(0.0, index=df.index)
    pos, out = 0.0, []
    for i in range(len(df)):
        m, u, lo_, px = mid.iat[i], upper.iat[i], lower.iat[i], c.iat[i]
        if np.isnan(m) or np.isnan(u):
            out.append(pos); continue
        if pos == 0:
            if px < lo_: pos = 1.0
            elif px > u: pos = -1.0
        elif pos == 1 and px >= m: pos = 0.0
        elif pos == -1 and px <= m: pos = 0.0
        out.append(pos)
    state[:] = out
    return state


def s_vwap_reversion(df, band_pips_getter=None):
    """Fade deviations from the session VWAP back toward it."""
    vw = vwap_session(df)
    c = df["Closing"]
    state = pd.Series(0.0, index=df.index)
    pos, out = 0.0, []
    # deviation threshold: 0.15% of price (works across pairs without pip math)
    for i in range(len(df)):
        v, px = vw.iat[i], c.iat[i]
        if np.isnan(v):
            out.append(pos); continue
        thr = v * 0.0015
        if pos == 0:
            if px < v - thr: pos = 1.0
            elif px > v + thr: pos = -1.0
        elif pos == 1 and px >= v: pos = 0.0
        elif pos == -1 and px <= v: pos = 0.0
        out.append(pos)
    state[:] = out
    return state


# name -> (function, warmup bars). Add new strategies here.
STRATEGIES: dict[str, tuple] = {
    "ema_cross_9_21":      (s_ema_cross, 21),
    "ema_cross_5_13":      (s_ema_cross_fast, 13),
    "ema_cross_20_50":     (s_ema_cross_slow, 50),
    "sma_price_20":        (lambda d: s_sma_price(d, 20), 20),
    "macd_12_26_9":        (s_macd, 35),
    "rsi_reversion_14":    (s_rsi_reversion, 14),
    "rsi_trend_14":        (s_rsi_trend, 14),
    "stoch_reversion_14":  (s_stoch_reversion, 17),
    "bollinger_reversion": (s_bollinger_reversion, 20),
    "bollinger_breakout":  (s_bollinger_breakout, 20),
    "donchian_breakout_20":(s_donchian_breakout, 21),
    "zscore_reversion_20": (s_zscore_reversion, 20),
    "momentum_roc_10":     (s_momentum_roc, 10),
    "keltner_reversion":   (s_keltner_reversion, 20),
    "vwap_reversion":      (s_vwap_reversion, 5),
}


# ----------------------------------------------------------------------------
# CONFLUENCE strategies — each requires MULTIPLE indicators to agree before it
# takes a position. Fewer, higher-conviction trades (and fewer spread payments).
# Two shapes:
#   • trend/momentum: hold the position while ALL directional conditions align
#     (built from boolean Series via _state).
#   • reversion: enter when several oversold/overbought filters agree, hold until
#     price returns to the mean (built via _revert).
# ----------------------------------------------------------------------------
def _state(long_cond: pd.Series, short_cond: pd.Series) -> pd.Series:
    """Instantaneous desired state: +1 where every long condition is True, -1
    where every short condition is True, else 0 (flat)."""
    st = pd.Series(0.0, index=long_cond.index)
    st[long_cond.fillna(False)] = 1.0
    st[short_cond.fillna(False)] = -1.0
    return st


def _revert(entry_long, exit_long, entry_short, exit_short) -> pd.Series:
    """Stateful reversion: go long when entry_long fires, stay long until
    exit_long, and symmetrically for shorts. Lets a mean-reversion trade be held
    from the extreme back to the mean instead of flickering."""
    idx = entry_long.index
    el = entry_long.fillna(False).to_numpy()
    xl = exit_long.fillna(False).to_numpy()
    es = entry_short.fillna(False).to_numpy()
    xs = exit_short.fillna(False).to_numpy()
    out = np.zeros(len(idx)); pos = 0.0
    for i in range(len(idx)):
        if pos == 0:
            if el[i]: pos = 1.0
            elif es[i]: pos = -1.0
        elif pos == 1 and xl[i]: pos = 0.0
        elif pos == -1 and xs[i]: pos = 0.0
        out[i] = pos
    return pd.Series(out, index=idx)


# ── trend / momentum confluence (all conditions must agree) ─────────────────
def c_ema_macd_rsi(df):
    e9, e21 = ema(df["Closing"], 9), ema(df["Closing"], 21)
    ml, ms = macd(df["Closing"])
    r = rsi(df["Closing"], 14)
    return _state((e9 > e21) & (ml > ms) & (r > 50),
                  (e9 < e21) & (ml < ms) & (r < 50))


def c_ema_adx(df):
    e20, e50, a = ema(df["Closing"], 20), ema(df["Closing"], 50), adx(df, 14)
    return _state((e20 > e50) & (a > 25), (e20 < e50) & (a > 25))


def c_ma_ribbon(df):
    c, e9, e21, e50 = df["Closing"], ema(df["Closing"], 9), ema(df["Closing"], 21), ema(df["Closing"], 50)
    return _state((c > e9) & (e9 > e21) & (e21 > e50),
                  (c < e9) & (e9 < e21) & (e21 < e50))


def c_macd_adx(df):
    ml, ms = macd(df["Closing"]); a = adx(df, 14)
    return _state((ml > ms) & (a > 20), (ml < ms) & (a > 20))


def c_ema_stoch_rsi(df):
    e9, e21 = ema(df["Closing"], 9), ema(df["Closing"], 21)
    k = stoch_k(df, 14); r = rsi(df["Closing"], 14)
    return _state((e9 > e21) & (k > 50) & (r > 50),
                  (e9 < e21) & (k < 50) & (r < 50))


def c_roc_ema_macd(df):
    roc = df["Closing"].pct_change(10)
    e9, e21 = ema(df["Closing"], 9), ema(df["Closing"], 21)
    ml, ms = macd(df["Closing"])
    return _state((roc > 0) & (e9 > e21) & (ml > ms),
                  (roc < 0) & (e9 < e21) & (ml < ms))


def c_vwap_ema(df):
    vw = vwap_session(df); e9, e21 = ema(df["Closing"], 9), ema(df["Closing"], 21)
    return _state((df["Closing"] > vw) & (e9 > e21),
                  (df["Closing"] < vw) & (e9 < e21))


def c_sma_adx(df):
    s = sma(df["Closing"], 50); a = adx(df, 14)
    return _state((df["Closing"] > s) & (a > 25), (df["Closing"] < s) & (a > 25))


def c_bbreak_adx(df):
    mid = sma(df["Closing"], 20); sd = df["Closing"].rolling(20).std()
    a = adx(df, 14)
    return _state((df["Closing"] > mid + 2 * sd) & (a > 20),
                  (df["Closing"] < mid - 2 * sd) & (a > 20))


def c_donchian_vol(df):
    hh = df["High"].rolling(20).max().shift(1); ll = df["Low"].rolling(20).min().shift(1)
    v = vol_ratio(df, 20)
    return _state((df["Closing"] > hh) & (v > 1.2),
                  (df["Closing"] < ll) & (v > 1.2))


# ── reversion confluence (several filters agree, hold to the mean) ──────────
def c_bb_rsi_revert(df):
    mid = sma(df["Closing"], 20); sd = df["Closing"].rolling(20).std()
    c, r = df["Closing"], rsi(df["Closing"], 14)
    return _revert((c < mid - 2 * sd) & (r < 35), c >= mid,
                   (c > mid + 2 * sd) & (r > 65), c <= mid)


def c_bb_stoch_rsi_revert(df):
    mid = sma(df["Closing"], 20); sd = df["Closing"].rolling(20).std()
    c, r, k = df["Closing"], rsi(df["Closing"], 14), stoch_k(df, 14)
    return _revert((c < mid - 2 * sd) & (r < 30) & (k < 20), c >= mid,
                   (c > mid + 2 * sd) & (r > 70) & (k > 80), c <= mid)


def c_zscore_rsi_revert(df):
    m = sma(df["Closing"], 20); sd = df["Closing"].rolling(20).std().replace(0.0, np.nan)
    z = (df["Closing"] - m) / sd; r = rsi(df["Closing"], 14)
    return _revert((z < -2) & (r < 35), z >= 0, (z > 2) & (r > 65), z <= 0)


def c_keltner_rsi_revert(df):
    mid = ema(df["Closing"], 20); band = atr(df, 20) * 1.5
    c, r = df["Closing"], rsi(df["Closing"], 14)
    return _revert((c < mid - band) & (r < 40), c >= mid,
                   (c > mid + band) & (r > 60), c <= mid)


def c_rsi_stoch_revert(df):
    r, k = rsi(df["Closing"], 14), stoch_k(df, 14)
    return _revert((r < 30) & (k < 20), r >= 50, (r > 70) & (k > 80), r <= 50)


CONFLUENCE_STRATEGIES: dict[str, tuple] = {
    "conf_ema_macd_rsi":     (c_ema_macd_rsi, 35),
    "conf_ema_adx":          (c_ema_adx, 50),
    "conf_ma_ribbon":        (c_ma_ribbon, 50),
    "conf_macd_adx":         (c_macd_adx, 35),
    "conf_ema_stoch_rsi":    (c_ema_stoch_rsi, 21),
    "conf_roc_ema_macd":     (c_roc_ema_macd, 35),
    "conf_vwap_ema":         (c_vwap_ema, 21),
    "conf_sma_adx":          (c_sma_adx, 50),
    "conf_bbreak_adx":       (c_bbreak_adx, 20),
    "conf_donchian_vol":     (c_donchian_vol, 21),
    "conf_bb_rsi_revert":    (c_bb_rsi_revert, 20),
    "conf_bb_stoch_rsi_rev": (c_bb_stoch_rsi_revert, 20),
    "conf_zscore_rsi_rev":   (c_zscore_rsi_revert, 20),
    "conf_keltner_rsi_rev":  (c_keltner_rsi_revert, 20),
    "conf_rsi_stoch_rev":    (c_rsi_stoch_revert, 17),
}


# ----------------------------------------------------------------------------
# Adaptive strategies: react to the volatility regime instead of fixed thresholds.
# ----------------------------------------------------------------------------
def a_squeeze_breakout(df, n=20, k=2.0, mult=1.5):
    """Volatility squeeze: when the Bollinger bands have been inside the Keltner
    channel (quiet market) and come back out, take the side of the mean the close
    is on; hold until the close crosses back over the EMA."""
    c = df["Closing"]
    mid = sma(c, n); sd = c.rolling(n).std()
    e = ema(c, n); a = atr(df, n)
    squeezed = ((mid + k * sd) < (e + a * mult)) & ((mid - k * sd) > (e - a * mult))
    was = squeezed.shift(1, fill_value=False)
    release = was & ~squeezed
    return _revert(release & (c > mid), c < e, release & (c < mid), c > e)


def a_regime_switch(df, n=20, k=2.0, trend=25.0, quiet=20.0):
    """Trend-follow when ADX says there is a trend, fade the bands when it says
    there is none, and leave the position alone in between."""
    c = df["Closing"].to_numpy(float)
    e_fast = ema(df["Closing"], 20).to_numpy(float); e_slow = ema(df["Closing"], 50).to_numpy(float)
    mid_s = sma(df["Closing"], n); sd = df["Closing"].rolling(n).std()
    mid = mid_s.to_numpy(float)
    upper = (mid_s + k * sd).to_numpy(float); lower = (mid_s - k * sd).to_numpy(float)
    a = adx(df, 14).to_numpy(float)
    out = np.zeros(len(df)); pos = 0.0
    for i in range(len(df)):
        if a[i] > trend:
            pos = 1.0 if e_fast[i] > e_slow[i] else (-1.0 if e_fast[i] < e_slow[i] else 0.0)
        elif a[i] < quiet and not np.isnan(mid[i]):
            if pos == 0:
                if c[i] < lower[i]: pos = 1.0
                elif c[i] > upper[i]: pos = -1.0
            elif pos == 1 and c[i] >= mid[i]: pos = 0.0
            elif pos == -1 and c[i] <= mid[i]: pos = 0.0
        out[i] = pos
    return pd.Series(out, index=df.index)


def a_atr_trend(df, n=14, k=3.0):
    """Stop-and-reverse on a volatility stop: stay long while the close holds above
    a line trailing k ATRs below it, flip short when the close breaks the line."""
    c = df["Closing"].to_numpy(float)
    a = atr(df, n).to_numpy(float)
    out = np.zeros(len(df)); pos = 0.0; line = 0.0
    for i in range(len(df)):
        if pos == 0:
            if i >= 1:
                if c[i] > c[i - 1]: pos = 1.0; line = c[i] - k * a[i]
                elif c[i] < c[i - 1]: pos = -1.0; line = c[i] + k * a[i]
        elif pos == 1:
            if c[i] < line: pos = -1.0; line = c[i] + k * a[i]
            else: line = max(line, c[i] - k * a[i])
        else:
            if c[i] > line: pos = 1.0; line = c[i] - k * a[i]
            else: line = min(line, c[i] + k * a[i])
        out[i] = pos
    return pd.Series(out, index=df.index)


def a_donchian_expansion(df, n=20, m=50):
    """Channel breakout, taken only while volatility is expanding (ATR above its
    own average): breakouts in a contracting market tend to fail."""
    hh = df["High"].rolling(n).max().shift(1); ll = df["Low"].rolling(n).min().shift(1)
    a = atr(df, 14); a_avg = a.rolling(m).mean()
    return _state((df["Closing"] > hh) & (a > a_avg), (df["Closing"] < ll) & (a > a_avg))


ADAPTIVE_STRATEGIES: dict[str, tuple] = {
    "squeeze_breakout_20":   (a_squeeze_breakout, 21),
    "regime_switch_adx":     (a_regime_switch, 50),
    "atr_trend_14_3":        (a_atr_trend, 14),
    "donchian_expansion_20": (a_donchian_expansion, 64),
}


def select_strategies(name: str) -> dict[str, tuple]:
    if name == "confluence":
        return CONFLUENCE_STRATEGIES
    if name == "adaptive":
        return ADAPTIVE_STRATEGIES
    if name == "all":
        return {**STRATEGIES, **CONFLUENCE_STRATEGIES}
    if name == "sweep":
        import sweep  # imported here: sweep.py itself imports this module
        return {n: (fn, 0) for n, fn in sweep.build_strategies().items()}
    return STRATEGIES


# ----------------------------------------------------------------------------
# Execution engine
# ----------------------------------------------------------------------------
@dataclass
class Trade:
    session: str            # the trading-day the trade belongs to (one source file = one session)
    symbol: str
    strategy: str
    direction: str          # 'long' / 'short'
    entry_time: object
    entry_price: float      # BUY price for long, SELL price for short
    exit_time: object
    exit_price: float
    pips: float
    pnl: float
    bars_held: int
    exit_reason: str
    # The same four numbers before rounding, exactly as computed. They are not
    # written to the trades CSV; parity.py compares their bit patterns with the
    # replay engine's.
    entry_price_raw: float = float("nan")
    exit_price_raw: float = float("nan")
    pips_raw: float = float("nan")
    pnl_raw: float = float("nan")


RAW_COLUMNS = ["entry_price_raw", "exit_price_raw", "pips_raw", "pnl_raw"]


def run_strategy(df: pd.DataFrame, symbol: str, strat_name: str,
                 desired: pd.Series, cfg: Config, session: str) -> list[Trade]:
    """Event-driven execution of a desired-position series → trades.

    Anti-churn controls: `min_hold` blocks SIGNAL exits until a position has been
    held N bars (stops/targets still fire — risk management is never suppressed);
    `cooldown` delays re-entry after any close; `max_spread_pips` skips entries
    on bars where the bid/ask spread is too wide to be worth trading.
    """
    pip = pip_size(symbol)
    ask = df["Ask"].to_numpy(float)
    bid = df["Bid"].to_numpy(float)
    # Fill prices. Normally the data's bid/ask; with assumed_spread_pips set, we
    # synthesize a tighter (or wider) spread around the mid to answer "what if my
    # execution spread were X?". The REAL ask/bid still feed the spread filter.
    if cfg.assumed_spread_pips is not None:
        mid = (ask + bid) / 2.0
        h = cfg.assumed_spread_pips * pip / 2.0
        fill_ask, fill_bid = mid + h, mid - h
    else:
        fill_ask, fill_bid = ask, bid
    high = df["High"].to_numpy(float)
    low = df["Low"].to_numpy(float)
    open_ = df["Opening"].to_numpy(float)
    times = df["DateTimeOpen"].to_numpy()
    uses_atr = bool(cfg.stop_atr or cfg.target_atr or cfg.trail_atr)
    atr_v = atr(df, cfg.atr_period).to_numpy(float) if uses_atr else None
    hour = pd.DatetimeIndex(times).hour.to_numpy() if cfg.entry_hours else None
    if cfg.risk_per_trade and not (cfg.stop_pips or cfg.stop_atr):
        raise ValueError("risk_per_trade needs stop_pips or stop_atr")
    want = desired.fillna(0.0).to_numpy(float)
    n = len(df)

    # Weekend / large-gap handling: gap_after[i] is True when the time to the NEXT
    # bar exceeds flat_gap_hours (a weekend). We flatten at bar i and refuse to
    # carry a position or pending entry across the gap, so nothing is held through
    # the ~48h weekend (which the OHLC data can't model fills for honestly).
    gap_after = np.zeros(n, dtype=bool)
    if cfg.flat_gap_hours and n > 1:
        dt_h = (times[1:] - times[:-1]) / np.timedelta64(1, "h")
        gap_after[:-1] = dt_h > cfg.flat_gap_hours

    trades: list[Trade] = []
    pos = 0                 # -1 short, 0 flat, +1 long
    entry_px = entry_i = 0
    entry_t = None
    stop_lvl = tgt_lvl = None
    pending = 0             # direction to enter on this bar (decided last bar)
    sl_block = 0            # suppress re-entry in this dir until desired changes
    cooldown_until = -1     # no new entry before this bar index
    fav = 0.0               # best (most favorable) price reached since entry — for the trail
    trail_dist = cfg.trail_pips * pip if cfg.trail_pips else None   # per trade when ATR-scaled
    pnl_per_pip = cfg.units / 10000.0                               # per trade when risk-sized

    def stop_in_force():
        """The tighter of the hard stop and the trailing stop, and which one it is
        (the trail on a tie); (None, _) when neither is set."""
        lvl, reason = None, "stop"
        if stop_lvl is not None:
            lvl = stop_lvl
        if trail_dist is not None:
            tl = fav - trail_dist if pos == 1 else fav + trail_dist
            if lvl is None or (tl >= lvl if pos == 1 else tl <= lvl):
                lvl, reason = tl, "trail"
        return lvl, reason

    def close(i, price, reason):
        nonlocal pos, entry_px, entry_i, entry_t, stop_lvl, tgt_lvl, cooldown_until
        d = pos
        pips = (price - entry_px) / pip * d
        # Standardized $ so it's comparable ACROSS pairs: $1 per pip per 10k units
        # (the usual FX convention for USD-quote majors, ~$10/pip per standard lot).
        # Avoids the yen-pip-counts-100x distortion of raw quote-currency P&L.
        pnl = pips * pnl_per_pip
        trades.append(Trade(
            session, symbol, strat_name, "long" if d == 1 else "short",
            entry_t, round(entry_px, 6), times[i], round(price, 6),
            round(pips, 2), round(pnl, 4), i - entry_i, reason,
            float(entry_px), float(price), float(pips), float(pnl)))
        pos = 0
        stop_lvl = tgt_lvl = None
        cooldown_until = i + cfg.cooldown

    for i in range(n):
        # 1) manage open position: resting stop / trailing stop / target checked
        #    intrabar (always active — min_hold never blocks risk exits). The
        #    trailing stop ratchets with the best price reached, so a winner is
        #    only closed once it gives back `trail_pips` from its peak.
        if pos != 0:
            # Prices a close would trade at: with quote_side_exits a long is sold at
            # the bid and a short bought back at the ask, half a spread from the mid
            # prices the candle records. (Positive zero offset = mid, the old model.)
            if cfg.quote_side_exits:
                hs = (fill_ask[i] - fill_bid[i]) / 2.0
                off = -hs if pos == 1 else hs
                hi, lo, op = high[i] + off, low[i] + off, open_[i] + off
            else:
                hi, lo, op = high[i], low[i], open_[i]

            # 1a) a candle that opens beyond a level fills at the open: the level in
            #     force is the one left by the previous candles, since nothing of
            #     this candle has happened yet.
            if cfg.gap_fills:
                lvl, reason = stop_in_force()
                if pos == 1:
                    if lvl is not None and op <= lvl:
                        close(i, op, reason); sl_block = 1
                    elif tgt_lvl is not None and op >= tgt_lvl:
                        close(i, op, "target"); sl_block = 1
                else:
                    if lvl is not None and op >= lvl:
                        close(i, op, reason); sl_block = -1
                    elif tgt_lvl is not None and op <= tgt_lvl:
                        close(i, op, "target"); sl_block = -1

            # 1b) inside the candle
            if pos == 1:
                fav = max(fav, hi)
                lvl, reason = stop_in_force()
                if lvl is not None and lo <= lvl:
                    close(i, lvl, reason); sl_block = 1
                elif tgt_lvl is not None and hi >= tgt_lvl:
                    close(i, tgt_lvl, "target"); sl_block = 1
            elif pos == -1:
                fav = min(fav, lo)
                lvl, reason = stop_in_force()
                if lvl is not None and hi >= lvl:
                    close(i, lvl, reason); sl_block = -1
                elif tgt_lvl is not None and lo <= tgt_lvl:
                    close(i, tgt_lvl, "target"); sl_block = -1

        # 2) fill a pending entry decided on the previous bar (next-bar fill)
        if pos == 0 and pending != 0:
            spread_p = (ask[i] - bid[i]) / pip
            too_wide = cfg.max_spread_pips is not None and spread_p > cfg.max_spread_pips
            if hour is not None:
                h0, h1 = cfg.entry_hours
                inside = (h0 <= hour[i] < h1) if h0 < h1 else (hour[i] >= h0 or hour[i] < h1)
            else:
                inside = True
            before_gap = cfg.no_entry_before_gap and gap_after[i]
            # ATR as it stood when the entry was decided (the previous candle); an
            # undefined or zero ATR gives no usable distance, so the entry is dropped.
            a = atr_v[i - 1] if uses_atr else 0.0
            no_atr = uses_atr and not (a > 0)
            if i < cooldown_until or too_wide or not inside or before_gap or no_atr:
                pending = 0     # skipped (re-arms if the signal persists)
            else:
                stop_dist = cfg.stop_atr * a if cfg.stop_atr else (cfg.stop_pips * pip if cfg.stop_pips else None)
                tgt_dist = cfg.target_atr * a if cfg.target_atr else (cfg.target_pips * pip if cfg.target_pips else None)
                trail_dist = cfg.trail_atr * a if cfg.trail_atr else (cfg.trail_pips * pip if cfg.trail_pips else None)
                if pending == 1:
                    entry_px = fill_ask[i]                 # BUY at ask
                    if stop_dist is not None: stop_lvl = entry_px - stop_dist
                    if tgt_dist is not None:  tgt_lvl = entry_px + tgt_dist
                else:
                    entry_px = fill_bid[i]                 # SELL (short) at bid
                    if stop_dist is not None: stop_lvl = entry_px + stop_dist
                    if tgt_dist is not None:  tgt_lvl = entry_px - tgt_dist
                if cfg.risk_per_trade:
                    pnl_per_pip = cfg.risk_per_trade / (stop_dist / pip)
                pos, entry_i, entry_t = pending, i, times[i]
                # seed the trailing-stop peak: the entry price, or with quote-side
                # exits the price the position could be closed at right now
                if cfg.quote_side_exits:
                    fav = fill_bid[i] if pos == 1 else fill_ask[i]
                else:
                    fav = entry_px
                pending = 0
                continue  # no same-bar exit on the entry bar

        # 3) decide for the next bar from the desired state at this bar's close
        d = int(want[i])
        if d != sl_block:
            sl_block = 0                                # desired changed → unblock
        if pos == 0:
            if d != 0 and d != sl_block:
                pending = d
        elif d != pos and (i - entry_i) >= cfg.min_hold:  # flip/flat, once min-hold met
            close(i, fill_bid[i] if pos == 1 else fill_ask[i], "signal")
            if d != 0 and d != sl_block:
                pending = d

        # 4) weekend / large-gap flat: close out and don't carry across the gap
        if gap_after[i]:
            if pos != 0:
                close(i, fill_bid[i] if pos == 1 else fill_ask[i], "gap")
            pending = 0

    # end of day: flatten any open position at the last bar's exit price
    if pos != 0 and cfg.flatten_eod:
        i = n - 1
        close(i, fill_bid[i] if pos == 1 else fill_ask[i], "eod")

    return trades


# ----------------------------------------------------------------------------
# Data + runner
# ----------------------------------------------------------------------------
def _resolve_paths(csv: str) -> list[str]:
    """--csv may be a single file, a folder (all *.csv in it), or a glob
    (e.g. 'data/candles_*.csv') — so you can run all five daily files at once."""
    if os.path.isdir(csv):
        return sorted(glob.glob(os.path.join(csv, "*.csv")))
    if any(ch in csv for ch in "*?["):
        return sorted(glob.glob(csv))
    return [csv]


def resample_tf(sdf: pd.DataFrame, n: int) -> pd.DataFrame:
    """Aggregate a single (session, symbol) 1-min frame into n-minute bars.
    OHLC rolls up the usual way; Bid/Ask take the bar's last snapshot."""
    s = sdf.sort_values("DateTimeOpen").set_index("DateTimeOpen")
    agg = {"Opening": "first", "High": "max", "Low": "min", "Closing": "last",
           "Volume": "sum", "Bid": "last", "Ask": "last"}
    r = s.resample(f"{n}min").agg(agg).dropna(subset=["Closing"]).reset_index()
    r["Symbol"] = sdf["Symbol"].iloc[0]
    r["session"] = sdf["session"].iloc[0]
    r["DateTimeClose"] = r["DateTimeOpen"] + pd.Timedelta(minutes=n)
    return r.reset_index(drop=True)


def load(cfg: Config) -> pd.DataFrame:
    paths = _resolve_paths(cfg.csv)
    if not paths:
        return pd.DataFrame()
    frames = []
    for p in paths:
        f = pd.read_csv(p, encoding="utf-8-sig")
        f["DateTimeOpen"] = pd.to_datetime(f["DateTimeOpen"], errors="coerce")
        # Each source file holds one trading day ("session") — all pairs, or one
        # pair (candles_<day>_<PAIR>.csv) — even though a 24h file crosses
        # midnight. Label it by its earliest calendar date so grouping is per
        # day, not split at midnight. Falls back to the filename if undated.
        first = f["DateTimeOpen"].min()
        f["session"] = first.date().isoformat() if pd.notna(first) else os.path.splitext(os.path.basename(p))[0]
        frames.append(f)
    df = pd.concat(frames, ignore_index=True) if len(frames) > 1 else frames[0]
    if "RowId" in df:  # de-dup exact duplicate candles if files overlap
        df = df.drop_duplicates(subset="RowId")
    if len(paths) > 1:
        names = [os.path.basename(p) for p in paths]
        shown = ", ".join(names) if len(names) <= 6 else f"{names[0]} ... {names[-1]}"
        print(f"Loaded {len(paths)} file(s): {shown}")
    for col in ("DateTimeClose", "DateTimeInsert"):
        if col in df:
            df[col] = pd.to_datetime(df[col], errors="coerce")
    df["day"] = df["session"]
    if cfg.day:
        df = df[df["day"] == cfg.day]
    return df


def summarize(trades: pd.DataFrame) -> pd.DataFrame:
    if trades.empty:
        return pd.DataFrame()

    def agg(g):
        wins = (g["pnl"] > 0).sum()
        gross_win = g.loc[g["pnl"] > 0, "pnl"].sum()
        gross_loss = -g.loc[g["pnl"] < 0, "pnl"].sum()
        return pd.Series({
            "trades": len(g),
            "wins": int(wins),
            "win_rate": round(wins / len(g), 3),
            "total_pips": round(g["pips"].sum(), 1),
            "avg_pips": round(g["pips"].mean(), 2),
            "total_pnl": round(g["pnl"].sum(), 2),
            "avg_pnl": round(g["pnl"].mean(), 4),
            "max_win": round(g["pnl"].max(), 2),
            "max_loss": round(g["pnl"].min(), 2),
            "profit_factor": round(gross_win / gross_loss, 2) if gross_loss > 0 else np.inf,
        })

    per = trades.groupby(["strategy", "symbol"]).apply(agg, include_groups=False).reset_index()
    allsym = trades.groupby("strategy").apply(agg, include_groups=False).reset_index()
    allsym.insert(1, "symbol", "ALL")
    return pd.concat([allsym, per], ignore_index=True)


def per_symbol_report(candles: pd.DataFrame, trades: pd.DataFrame) -> pd.DataFrame:
    """Per-symbol median spread (the cost) next to per-symbol trade P&L."""
    c = candles.copy()
    c["_pip"] = c["Symbol"].map(pip_size)
    c["_spread"] = (c["Ask"] - c["Bid"]) / c["_pip"]
    spread = c.groupby("Symbol")["_spread"].median().round(2)

    rows = []
    for sym in sorted(candles["Symbol"].unique()):
        g = trades[trades["symbol"] == sym] if not trades.empty else trades
        n = len(g)
        rows.append({
            "symbol": sym,
            "median_spread_pips": spread.get(sym, float("nan")),
            "trades": n,
            "total_pips": round(g["pips"].sum(), 1) if n else 0.0,
            "avg_pips": round(g["pips"].mean(), 2) if n else 0.0,
            "total_pnl": round(g["pnl"].sum(), 2) if n else 0.0,
            "win_rate": round((g["pnl"] > 0).mean(), 3) if n else 0.0,
        })
    return pd.DataFrame(rows).sort_values("total_pips", ascending=False)


def simulate(cfg: Config, df: pd.DataFrame) -> list[Trade]:
    """Run every strategy of cfg.strategy_set over the loaded candles and return
    the trades, in (session, symbol, strategy) order per day or (symbol,
    strategy) order in continuous mode. No files are written."""
    strategies = select_strategies(cfg.strategy_set)
    all_trades: list[Trade] = []
    if cfg.continuous:
        # One continuous series per pair across the whole period (carry across days).
        for symbol, sdf in df.groupby("Symbol"):
            sdf = sdf.sort_values("DateTimeOpen").reset_index(drop=True)
            if cfg.timeframe and cfg.timeframe > 1:
                sdf = resample_tf(sdf, cfg.timeframe)
            for name, (fn, _warmup) in strategies.items():
                desired = pd.Series(fn(sdf), index=sdf.index)
                all_trades.extend(run_strategy(sdf, symbol, name, desired, cfg, "period"))
    else:
        # Per-day (intraday): reset flat at every session's open.
        for session, day_df in df.groupby("session"):
            for symbol, sdf in day_df.groupby("Symbol"):
                sdf = sdf.sort_values("DateTimeOpen").reset_index(drop=True)
                if cfg.timeframe and cfg.timeframe > 1:
                    sdf = resample_tf(sdf, cfg.timeframe)
                for name, (fn, _warmup) in strategies.items():
                    desired = pd.Series(fn(sdf), index=sdf.index)
                    all_trades.extend(run_strategy(sdf, symbol, name, desired, cfg, session))
    return all_trades


def run(cfg: Config):
    df = load(cfg)
    if df.empty:
        print("No rows for the requested day. Check --csv / --day.")
        return
    os.makedirs(cfg.out, exist_ok=True)

    strategies = select_strategies(cfg.strategy_set)
    all_trades = simulate(cfg, df)
    tdf = pd.DataFrame([t.__dict__ for t in all_trades])
    tdf = tdf.drop(columns=RAW_COLUMNS, errors="ignore")
    # In continuous mode a trade spans the month; tag it by its ENTRY DATE so the
    # cross-day ledger / --rank still measures day-by-day consistency.
    if cfg.continuous and not tdf.empty:
        tdf["session"] = pd.to_datetime(tdf["entry_time"]).dt.date.astype(str)
    days = sorted(df["day"].unique())
    tag = days[0] if len(days) == 1 else f"{days[0]}_to_{days[-1]}"

    trades_path = os.path.join(cfg.out, f"trades_{tag}.csv")
    summary_path = os.path.join(cfg.out, f"summary_{tag}.csv")
    tdf.to_csv(trades_path, index=False)
    sdf_summary = summarize(tdf)
    sdf_summary.to_csv(summary_path, index=False)

    # Update the cross-day consistency ledger (idempotent per day: re-running a
    # day REPLACES its rows instead of appending duplicates, so running your five
    # daily files — or re-running one — always leaves one clean row per day).
    if not tdf.empty:
        ledger = os.path.join(cfg.out, "strategy_daily.csv")
        new_rows = []
        for day, g in tdf.groupby("session"):
            daily = summarize(g)
            daily = daily[daily["symbol"] == "ALL"].copy()
            daily.insert(0, "day", day)
            new_rows.append(daily)
        new_df = pd.concat(new_rows, ignore_index=True)
        if os.path.exists(ledger):
            old = pd.read_csv(ledger)
            old = old[~old["day"].astype(str).isin(new_df["day"].astype(str))]
            new_df = pd.concat([old, new_df], ignore_index=True)
        new_df.sort_values(["day", "strategy"]).to_csv(ledger, index=False)

    # Per-symbol report: median spread (the tax) alongside per-symbol P&L, so you
    # can see which pairs are worth trading and which the spread eats alive.
    sym_report = per_symbol_report(df, tdf)
    sym_path = os.path.join(cfg.out, f"symbol_report_{tag}.csv")
    sym_report.to_csv(sym_path, index=False)

    # Console: rank the day's strategies by total pips.
    print(f"\nDay(s): {tag}   symbols: {df['Symbol'].nunique()}   "
          f"strategies: {len(strategies)} ({cfg.strategy_set})   trades: {len(tdf)}   "
          f"[min_hold={cfg.min_hold} cooldown={cfg.cooldown} "
          f"max_spread={cfg.max_spread_pips} stop={cfg.stop_pips} "
          f"target={cfg.target_pips} trail={cfg.trail_pips} "
          f"assumed_spread={cfg.assumed_spread_pips}]")
    if not sdf_summary.empty:
        board = (sdf_summary[sdf_summary["symbol"] == "ALL"]
                 .sort_values("total_pips", ascending=False)
                 [["strategy", "trades", "win_rate", "total_pips", "total_pnl", "profit_factor"]])
        print("\n=== strategy leaderboard (this run, all symbols) ===")
        print(board.to_string(index=False))
    if not sym_report.empty:
        print("\n=== per-symbol report (spread = the tax) ===")
        print(sym_report.to_string(index=False))
    print(f"\nWrote:\n  {trades_path}\n  {summary_path}\n  {sym_path}"
          f"\n  {os.path.join(cfg.out,'strategy_daily.csv')} (appended)")


def rank(cfg: Config):
    """Rank strategies for CONSISTENCY across every day accumulated in the ledger."""
    ledger = os.path.join(cfg.out, "strategy_daily.csv")
    if not os.path.exists(ledger):
        print("No strategy_daily.csv yet — run at least one day first.")
        return
    d = pd.read_csv(ledger)

    def agg(g):
        return pd.Series({
            "days": g["day"].nunique(),
            "days_profitable": int((g["total_pips"] > 0).sum()),
            "pct_days_profitable": round((g["total_pips"] > 0).mean(), 3),
            "mean_daily_pips": round(g["total_pips"].mean(), 1),
            "median_daily_pips": round(g["total_pips"].median(), 1),
            "std_daily_pips": round(g["total_pips"].std(ddof=0), 1),
            "total_pips": round(g["total_pips"].sum(), 1),
            "mean_win_rate": round(g["win_rate"].mean(), 3),
        })

    out = d.groupby("strategy").apply(agg, include_groups=False).reset_index()
    # Consistency score: reward mean return AND how often it's positive, penalize variance.
    out["consistency_score"] = (
        out["mean_daily_pips"] * out["pct_days_profitable"]
        / (1 + out["std_daily_pips"])
    ).round(3)
    out = out.sort_values(["pct_days_profitable", "mean_daily_pips"], ascending=False)
    path = os.path.join(cfg.out, "strategy_ranking.csv")
    out.to_csv(path, index=False)
    print("=== cross-day strategy consistency ranking ===")
    print(out.to_string(index=False))
    print(f"\nWrote {path}")


# ----------------------------------------------------------------------------
def parse_args() -> tuple[Config, bool]:
    default_csv = os.path.join(os.path.dirname(os.path.abspath(__file__)), "data_1min")
    p = argparse.ArgumentParser(description="Forex 1-min scalp strategy backtest / search.")
    p.add_argument("--csv", default=default_csv, help="candles CSV file, folder or glob (default: data_1min/)")
    p.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "output"))
    p.add_argument("--day", default=None, help="restrict to YYYY-MM-DD (default: all days in file)")
    p.add_argument("--units", type=float, default=10000, help="position size in base units")
    p.add_argument("--stop-pips", type=float, default=8.0, help="stop-loss in pips (0 = off)")
    p.add_argument("--target-pips", type=float, default=12.0, help="take-profit in pips (0 = off)")
    p.add_argument("--min-hold", type=int, default=0,
                   help="min bars held before a SIGNAL exit is allowed (stops/targets still fire) — cuts whipsaw churn")
    p.add_argument("--cooldown", type=int, default=0,
                   help="bars to wait after a close before a new entry — cuts re-entry churn")
    p.add_argument("--max-spread-pips", type=float, default=0.0,
                   help="skip entries when the bar's bid/ask spread exceeds this (0 = no filter)")
    p.add_argument("--trail-pips", type=float, default=0.0,
                   help="trailing stop in pips — exit when price retraces this far from its best "
                        "point (0 = off). Lets winners run; pair with --target-pips 0 to uncap them.")
    p.add_argument("--assumed-spread-pips", type=float, default=0.0,
                   help="what-if execution spread: price fills at mid ± this/2 instead of the data's "
                        "bid/ask (0 = use real bid/ask). The real spread still drives --max-spread-pips.")
    p.add_argument("--timeframe", type=int, default=1,
                   help="resample 1-min candles to this many minutes (e.g. 5). Fewer bars -> fewer "
                        "trades -> far less spread paid. Indicator lengths stay the same in BARS.")
    p.add_argument("--strategy-set", choices=["simple", "confluence", "all", "sweep", "adaptive"], default="simple",
                   help="which strategy set to run: 'simple' (15 single-indicator), 'confluence' "
                        "(15 multi-indicator combos), 'all' (30), or 'sweep' (the 71 of sweep.py).")
    p.add_argument("--flat-gap-hours", type=float, default=0.0,
                   help="with --continuous: close positions before any gap in the data longer than "
                        "this many hours, e.g. 6 for weekends (0 = hold through).")
    p.add_argument("--stop-atr", type=float, default=0.0, help="stop-loss as a multiple of ATR at entry (replaces --stop-pips)")
    p.add_argument("--target-atr", type=float, default=0.0, help="take-profit as a multiple of ATR at entry (replaces --target-pips)")
    p.add_argument("--trail-atr", type=float, default=0.0, help="trailing stop as a multiple of ATR at entry (replaces --trail-pips)")
    p.add_argument("--atr-period", type=int, default=14, help="ATR length in bars for the --*-atr options")
    p.add_argument("--risk-per-trade", type=float, default=0.0,
                   help="size each trade so its stop distance loses this much (0 = fixed --units)")
    p.add_argument("--gap-fills", action="store_true",
                   help="fill at the open when a candle opens beyond a stop or target")
    p.add_argument("--quote-side-exits", action="store_true",
                   help="test stops, targets and trails on the bid (longs) or ask (shorts), not the mid")
    p.add_argument("--no-entry-before-gap", action="store_true",
                   help="with --flat-gap-hours: do not enter on the last candle before a gap")
    p.add_argument("--entry-hours", default="", metavar="START-END",
                   help="only enter on candles opening in these UTC hours, e.g. 7-17 (21-3 wraps midnight)")
    p.add_argument("--continuous", action="store_true",
                   help="run the whole period as ONE series per pair (carry positions across "
                        "days). Use for higher timeframes / swing holds. Off = intraday, flat each day.")
    p.add_argument("--rank", action="store_true", help="rank strategies across accumulated days and exit")
    a = p.parse_args()
    cfg = Config(
        csv=a.csv, out=a.out, day=a.day, units=a.units,
        stop_pips=a.stop_pips or None, target_pips=a.target_pips or None,
        min_hold=a.min_hold, cooldown=a.cooldown,
        max_spread_pips=a.max_spread_pips or None,
        trail_pips=a.trail_pips or None,
        assumed_spread_pips=a.assumed_spread_pips or None,
        timeframe=a.timeframe,
        strategy_set=a.strategy_set,
        continuous=a.continuous,
        flat_gap_hours=a.flat_gap_hours or None,
        stop_atr=a.stop_atr or None, target_atr=a.target_atr or None, trail_atr=a.trail_atr or None,
        atr_period=a.atr_period, risk_per_trade=a.risk_per_trade or None,
        gap_fills=a.gap_fills, quote_side_exits=a.quote_side_exits,
        no_entry_before_gap=a.no_entry_before_gap,
        entry_hours=tuple(int(x) for x in a.entry_hours.split("-")) if a.entry_hours else None,
    )
    if cfg.stop_atr: cfg.stop_pips = None
    if cfg.target_atr: cfg.target_pips = None
    return cfg, a.rank


if __name__ == "__main__":
    cfg, do_rank = parse_args()
    if do_rank:
        rank(cfg)
    else:
        run(cfg)
