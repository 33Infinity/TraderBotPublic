import {
  createChart,
  type CandlestickData,
  type HistogramData,
  type IChartApi,
  type ISeriesApi,
  type LineData,
  type SeriesMarker,
  type Time
} from 'lightweight-charts';
import {
  useEffect,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type MutableRefObject
} from 'react';
import type { CandleDTO, TradeDTO } from '@/api/types.ts';
import { calculateEMA } from '@/utils/ema.ts';
import { toUTCTimestamp } from '@/utils/time.ts';
import './ChartContainer.css';

type ChartContainerProps = {
  candles: CandleDTO[];
  emaPeriods: number[];
  trades: TradeDTO[];
  isLoading?: boolean;
};

const EMA_COLORS = ['#22c55e', '#f97316', '#06b6d4', '#a855f7', '#f43f5e'];

const createMarker = (trade: TradeDTO): SeriesMarker<Time>[] => {
  const entryMarker: SeriesMarker<Time> = {
    time: toUTCTimestamp(trade.entryTime),
    position: trade.side === 'LONG' ? 'belowBar' : 'aboveBar',
    shape: trade.side === 'LONG' ? 'arrowUp' : 'arrowDown',
    color: trade.side === 'LONG' ? '#22c55e' : '#f43f5e',
    text: `Entry ${trade.entryPrice.toFixed(4)}`
  };

  const markers: SeriesMarker<Time>[] = [entryMarker];

  if (trade.exitTime && trade.exitPrice !== null) {
    markers.push({
      time: toUTCTimestamp(trade.exitTime),
      position: trade.side === 'LONG' ? 'aboveBar' : 'belowBar',
      shape: trade.side === 'LONG' ? 'arrowDown' : 'arrowUp',
      color: '#facc15',
      text: `Exit ${trade.exitPrice.toFixed(4)}`
    });
  }

  return markers;
};

const useResizeObserver = (
  ref: MutableRefObject<HTMLDivElement | null>,
  chartRef: MutableRefObject<IChartApi | null>
) => {
  useEffect(() => {
    if (!ref.current || !chartRef.current) {
      return;
    }

    const observer = new ResizeObserver((entries) => {
      for (const entry of entries) {
        chartRef.current?.applyOptions({
          width: entry.contentRect.width,
          height: entry.contentRect.height
        });
      }
    });

    observer.observe(ref.current);

    return () => observer.disconnect();
  }, [chartRef, ref]);
};

export const ChartContainer = ({
  candles,
  emaPeriods,
  trades,
  isLoading = false
}: ChartContainerProps) => {
  const containerRef = useRef<HTMLDivElement | null>(null);
  const chartRef = useRef<IChartApi | null>(null);
  const candleSeriesRef = useRef<ISeriesApi<'Candlestick'> | null>(null);
  const volumeSeriesRef = useRef<ISeriesApi<'Histogram'> | null>(null);
  const emaSeriesMap = useRef<Map<number, ISeriesApi<'Line'>>>(new Map());
  const [isReady, setIsReady] = useState(false);

  const candleData = useMemo<CandlestickData[]>(() => {
    if (!candles.length) {
      return [];
    }

    return candles.map((candle) => ({
      time: toUTCTimestamp(candle.timestamp),
      open: candle.open,
      high: candle.high,
      low: candle.low,
      close: candle.close
    }));
  }, [candles]);

  const volumeData = useMemo<HistogramData<Time>[]>(() => {
    if (!candles.length) {
      return [];
    }

    return candles.map((candle) => {
      const bullish = candle.close >= candle.open;
      return {
        time: toUTCTimestamp(candle.timestamp),
        value: candle.volume ?? 0,
        color: bullish ? '#22c55e4d' : '#ef44444d'
      };
    });
  }, [candles]);

  const markers = useMemo<SeriesMarker<Time>[]>(() => {
    if (!trades.length) {
      return [];
    }

    return trades.flatMap(createMarker);
  }, [trades]);

  const emaData = useMemo(() => {
    const map = new Map<number, LineData[]>();
    emaPeriods.forEach((period) => {
      const data = calculateEMA(candles, period);
      if (data.length) {
        map.set(period, data);
      }
    });

    return map;
  }, [candles, emaPeriods]);

  useLayoutEffect(() => {
    if (!containerRef.current) {
      return;
    }

    if (chartRef.current) {
      return;
    }

    const chart = createChart(containerRef.current, {
      layout: {
        background: { color: 'transparent' },
        textColor: getComputedStyle(document.documentElement).getPropertyValue(
          '--foreground'
        )
      },
      rightPriceScale: {
        borderColor: 'rgba(255, 255, 255, 0.12)'
      },
      leftPriceScale: {
        visible: false
      },
      timeScale: {
        borderColor: 'rgba(255, 255, 255, 0.12)',
        timeVisible: true,
        secondsVisible: false
      },
      crosshair: {
        mode: 1
      },
      grid: {
        horzLines: {
          color: 'rgba(148, 163, 184, 0.12)'
        },
        vertLines: {
          color: 'rgba(148, 163, 184, 0.12)'
        }
      }
    });

    const candleSeries = chart.addCandlestickSeries({
      upColor: '#22c55e',
      borderUpColor: '#22c55e',
      wickUpColor: '#22c55e',
      downColor: '#ef4444',
      borderDownColor: '#ef4444',
      wickDownColor: '#ef4444',
      priceLineVisible: true
    });

    const volumeSeries = chart.addHistogramSeries({
      priceFormat: {
        type: 'volume'
      },
      priceScaleId: 'volume',
      color: '#334155'
    });

    chart.priceScale('volume').applyOptions({
      scaleMargins: {
        top: 0.8,
        bottom: 0
      }
    });

    chart.priceScale('right').applyOptions({
      scaleMargins: {
        top: 0.1,
        bottom: 0.25
      }
    });

    const emaRegistry = emaSeriesMap.current;

    chartRef.current = chart;
    candleSeriesRef.current = candleSeries;
    volumeSeriesRef.current = volumeSeries;
    setIsReady(true);

    return () => {
      emaRegistry.forEach((series) => {
        chart.removeSeries(series);
      });
      emaRegistry.clear();
      chart.removeSeries(candleSeries);
      chart.removeSeries(volumeSeries);
      chart.remove();
      chartRef.current = null;
      candleSeriesRef.current = null;
      volumeSeriesRef.current = null;
      setIsReady(false);
    };
  }, []);

  useResizeObserver(containerRef, chartRef);

  useEffect(() => {
    if (!isReady || !candleSeriesRef.current) {
      return;
    }

    candleSeriesRef.current.setData(candleData);
    if (markers.length) {
      candleSeriesRef.current.setMarkers(markers);
    } else {
      candleSeriesRef.current.setMarkers([]);
    }

    if (candleData.length) {
      chartRef.current?.timeScale().fitContent();
    }
  }, [candleData, isReady, markers]);

  useEffect(() => {
    if (!isReady || !volumeSeriesRef.current) {
      return;
    }

    volumeSeriesRef.current.setData(volumeData);
  }, [isReady, volumeData]);

  useEffect(() => {
    if (!isReady || !chartRef.current || !candleSeriesRef.current) {
      return;
    }

    const activePeriods = new Set(emaPeriods);

    // Remove stale EMA series
    emaSeriesMap.current.forEach((series, period) => {
      if (!activePeriods.has(period)) {
        chartRef.current?.removeSeries(series);
        emaSeriesMap.current.delete(period);
      }
    });

    let colorIndex = 0;
    emaPeriods.forEach((period) => {
      const data = emaData.get(period);

      if (!data?.length) {
        return;
      }

      let series = emaSeriesMap.current.get(period);
      if (!series) {
        series = chartRef.current!.addLineSeries({
          priceScaleId: 'right',
          color: EMA_COLORS[colorIndex % EMA_COLORS.length],
          lineWidth: 2
        });
        emaSeriesMap.current.set(period, series);
      }

      series.setData(data);
      colorIndex += 1;
    });
  }, [emaData, emaPeriods, isReady]);

  if (!candles.length && !isLoading) {
    return (
      <div className="chart-placeholder">
        <p>No candle data available for selection.</p>
      </div>
    );
  }

  return (
    <div className="chart-card">
      {isLoading && <div className="chart-overlay">Loading…</div>}
      <div ref={containerRef} className="chart-container" />
    </div>
  );
};

