export type CandleDTO = {
  symbol: string;
  timeframe: string | null;
  timestamp: string;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number | null;
};

export type TradeDTO = {
  id: number;
  symbol: string;
  side: 'LONG' | 'SHORT';
  entryTime: string;
  exitTime: string | null;
  entryPrice: number;
  exitPrice: number | null;
  size: number | null;
  notes: string | null;
};

export type SymbolsResponse = {
  data: string[];
  meta: {
    defaultSymbol: string | null;
    defaultTimeframe: string | null;
    count: number;
  };
};

export type CandlesResponse = {
  data: CandleDTO[];
  meta: {
    count: number;
  };
};

export type TradesResponse = {
  data: TradeDTO[];
  meta: {
    count: number;
  };
};

