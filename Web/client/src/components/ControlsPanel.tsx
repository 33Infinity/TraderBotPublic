import { useMemo } from 'react';
import './ControlsPanel.css';

const DEFAULT_TIMEFRAMES = [
  '1m',
  '5m',
  '15m',
  '30m',
  '1H',
  '4H',
  '1D'
];

type ControlsPanelProps = {
  symbols: string[];
  selectedSymbol?: string;
  onSymbolChange: (symbol: string) => void;
  timeframe: string;
  onTimeframeChange: (timeframe: string) => void;
  limit: number;
  onLimitChange: (limit: number) => void;
  emaInput: string;
  onEmaInputChange: (value: string) => void;
  isLoading?: boolean;
  timeframes?: string[];
};

export const ControlsPanel = ({
  symbols,
  selectedSymbol,
  onSymbolChange,
  timeframe,
  onTimeframeChange,
  limit,
  onLimitChange,
  emaInput,
  onEmaInputChange,
  isLoading = false,
  timeframes
}: ControlsPanelProps) => {
  const timeframeOptions = useMemo(
    () => timeframes ?? DEFAULT_TIMEFRAMES,
    [timeframes]
  );

  return (
    <section className="controls">
      <div className="control">
        <label htmlFor="symbol-select">Symbol</label>
        <select
          id="symbol-select"
          value={selectedSymbol ?? ''}
          onChange={(event) => onSymbolChange(event.target.value)}
          disabled={!symbols.length || isLoading}
        >
          {!symbols.length && <option value="">No symbols</option>}
          {symbols.map((symbol) => (
            <option key={symbol} value={symbol}>
              {symbol}
            </option>
          ))}
        </select>
      </div>

      <div className="control">
        <label htmlFor="timeframe-select">Timeframe</label>
        <select
          id="timeframe-select"
          value={timeframe}
          onChange={(event) => onTimeframeChange(event.target.value)}
        >
          {timeframeOptions.map((option) => (
            <option key={option} value={option}>
              {option}
            </option>
          ))}
        </select>
      </div>

      <div className="control">
        <label htmlFor="limit-input">Candles</label>
        <input
          id="limit-input"
          type="number"
          min={50}
          max={2000}
          step={50}
          value={limit}
          onChange={(event) => onLimitChange(Number(event.target.value))}
        />
      </div>

      <div className="control control__ema">
        <label htmlFor="ema-input">EMAs</label>
        <input
          id="ema-input"
          type="text"
          placeholder="20,50"
          value={emaInput}
          onChange={(event) => onEmaInputChange(event.target.value)}
        />
        <span className="control__hint">Comma-separated periods</span>
      </div>
    </section>
  );
};

