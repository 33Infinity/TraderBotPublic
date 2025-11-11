import { useEffect, useMemo, useState } from 'react';
import { ChartContainer } from '@/components/ChartContainer.tsx';
import { ControlsPanel } from '@/components/ControlsPanel.tsx';
import { TradesTable } from '@/components/TradesTable.tsx';
import { useCandles } from '@/hooks/useCandles.ts';
import { useSymbols } from '@/hooks/useSymbols.ts';
import { useTrades } from '@/hooks/useTrades.ts';
import { DEFAULT_EMA_PERIODS, parseEmaInput } from '@/utils/ema.ts';
import './App.css';

const TIMEFRAME_OPTIONS = ['1m', '5m', '15m', '30m', '1H', '4H', '1D'];
const DEFAULT_LIMIT = 500;

function App() {
  const [selectedSymbol, setSelectedSymbol] = useState<string>();
  const [timeframe, setTimeframe] = useState<string>('1H');
  const [limit, setLimit] = useState<number>(DEFAULT_LIMIT);
  const [emaInput, setEmaInput] = useState<string>(
    DEFAULT_EMA_PERIODS.join(',')
  );
  const [hasTimeframeOverride, setHasTimeframeOverride] = useState(false);

  const emaPeriods = useMemo(() => parseEmaInput(emaInput), [emaInput]);

  const {
    data: symbolsResponse,
    isLoading: symbolsLoading,
    isError: symbolsError
  } = useSymbols();

  useEffect(() => {
    if (!selectedSymbol && symbolsResponse?.data?.length) {
      setSelectedSymbol(
        symbolsResponse.meta.defaultSymbol ?? symbolsResponse.data[0]
      );
    }
  }, [selectedSymbol, symbolsResponse]);

  useEffect(() => {
    if (
      symbolsResponse?.meta.defaultTimeframe &&
      !hasTimeframeOverride
    ) {
      setTimeframe(symbolsResponse.meta.defaultTimeframe);
    }
  }, [hasTimeframeOverride, symbolsResponse]);

  const candleParams = useMemo(() => {
    if (!selectedSymbol) {
      return undefined;
    }

    return {
      symbol: selectedSymbol,
      timeframe,
      limit
    };
  }, [limit, selectedSymbol, timeframe]);

  const {
    data: candlesResponse,
    isLoading: candlesLoading,
    isError: candlesError,
    error: candlesErrorObj
  } = useCandles(candleParams);

  const candleData = useMemo(
    () => candlesResponse?.data ?? [],
    [candlesResponse]
  );

  const tradesParams = useMemo(() => {
    if (!selectedSymbol || !candleData.length) {
      return undefined;
    }

    const from = candleData[0]?.timestamp;
    const to = candleData[candleData.length - 1]?.timestamp;

    return {
      symbol: selectedSymbol,
      from,
      to
    };
  }, [candleData, selectedSymbol]);

  const {
    data: tradesResponse,
    isLoading: tradesLoading,
    isError: tradesError,
    error: tradesErrorObj
  } = useTrades(tradesParams);

  const handleLimitChange = (value: number) => {
    if (Number.isNaN(value)) {
      return;
    }

    setLimit(Math.min(2000, Math.max(50, value)));
  };

  const handleEmaInputChange = (value: string) => {
    setEmaInput(value);
  };

  return (
    <div className="app">
      <header className="app__header">
        <div>
          <h1>TraderBot Market View</h1>
          <p className="app__subtitle">
            Visualise MSSQL candle data with EMAs, volume and trade markers.
          </p>
        </div>
      </header>

      <ControlsPanel
        symbols={symbolsResponse?.data ?? []}
        selectedSymbol={selectedSymbol}
        onSymbolChange={setSelectedSymbol}
        timeframe={timeframe}
        onTimeframeChange={(value) => {
          setHasTimeframeOverride(true);
          setTimeframe(value);
        }}
        limit={limit}
        onLimitChange={handleLimitChange}
        emaInput={emaInput}
        onEmaInputChange={handleEmaInputChange}
        isLoading={symbolsLoading}
        timeframes={TIMEFRAME_OPTIONS}
      />

      {symbolsError && (
        <div className="app__error">
          Unable to load symbols. Check your API server.
        </div>
      )}

      <main className="app__main">
        <ChartContainer
          candles={candleData}
          emaPeriods={emaPeriods}
          trades={tradesResponse?.data ?? []}
          isLoading={candlesLoading}
        />

        {candlesError && (
          <div className="app__error">
            {candlesErrorObj instanceof Error
              ? candlesErrorObj.message
              : 'Problem loading candles.'}
          </div>
        )}

        <TradesTable
          trades={tradesResponse?.data ?? []}
          isLoading={tradesLoading}
          error={
            tradesError
              ? tradesErrorObj instanceof Error
                ? tradesErrorObj.message
                : 'Problem loading trades.'
              : null
          }
        />
      </main>
    </div>
  );
}

export default App;
