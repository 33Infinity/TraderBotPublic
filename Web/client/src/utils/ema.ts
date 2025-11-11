import type { LineData } from 'lightweight-charts';
import type { CandleDTO } from '@/api/types.ts';
import { toUTCTimestamp } from './time.ts';

export const DEFAULT_EMA_PERIODS = [20, 50];

export const parseEmaInput = (input: string): number[] => {
  if (!input.trim()) {
    return DEFAULT_EMA_PERIODS;
  }

  const periods = input
    .split(',')
    .map((value) => Number.parseInt(value.trim(), 10))
    .filter((value) => Number.isFinite(value) && value > 1 && value <= 500);

  if (!periods.length) {
    return DEFAULT_EMA_PERIODS;
  }

  return Array.from(new Set(periods)).sort((a, b) => a - b);
};

export const calculateEMA = (
  candles: CandleDTO[],
  period: number
): LineData[] => {
  if (period <= 1 || candles.length < period) {
    return [];
  }

  const multiplier = 2 / (period + 1);
  const results: LineData[] = [];

  let ema = 0;
  for (let i = 0; i < period; i += 1) {
    ema += candles[i].close;
  }
  ema /= period;

  results.push({
    time: toUTCTimestamp(candles[period - 1].timestamp),
    value: Number(ema.toFixed(6))
  });

  for (let i = period; i < candles.length; i += 1) {
    const price = candles[i].close;
    ema = (price - ema) * multiplier + ema;

    results.push({
      time: toUTCTimestamp(candles[i].timestamp),
      value: Number(ema.toFixed(6))
    });
  }

  return results;
};

