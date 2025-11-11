import { getPool, sql } from '../db/pool.js';
import { env } from '../config/env.js';

export type CandleRow = {
  symbol: string;
  timeframe?: string | null;
  timestamp: Date;
  open: number;
  high: number;
  low: number;
  close: number;
  volume: number | null;
};

export type CandlesFilters = {
  symbol: string;
  timeframe?: string;
  from?: Date;
  to?: Date;
  limit?: number;
};

export const getAvailableSymbols = async (): Promise<string[]> => {
  const pool = await getPool();
  const query = `
    SELECT DISTINCT symbol
    FROM ${env.MSSQL_CANDLES_TABLE}
    ORDER BY symbol ASC;
  `;

  const result = await pool.request().query<{ symbol: string }>(query);

  return result.recordset.map((row) => row.symbol);
};

export const getCandles = async (
  filters: CandlesFilters
): Promise<CandleRow[]> => {
  const { symbol, timeframe, from, to, limit = env.DEFAULT_LIMIT } = filters;

  const pool = await getPool();
  const request = pool.request();

  request.input('symbol', sql.VarChar, symbol);
  request.input('limit', sql.Int, limit);

  if (timeframe) {
    request.input('timeframe', sql.VarChar, timeframe);
  }

  if (from) {
    request.input('from', sql.DateTime2, from);
  }

  if (to) {
    request.input('to', sql.DateTime2, to);
  }

  const timeframeFilter = timeframe ? 'AND timeframe = @timeframe' : '';
  const fromFilter = from ? 'AND [timestamp] >= @from' : '';
  const toFilter = to ? 'AND [timestamp] <= @to' : '';

  const query = `
    SELECT TOP (@limit)
      symbol,
      timeframe,
      [timestamp],
      open,
      high,
      low,
      close,
      volume
    FROM ${env.MSSQL_CANDLES_TABLE}
    WHERE symbol = @symbol
    ${timeframeFilter}
    ${fromFilter}
    ${toFilter}
    ORDER BY [timestamp] DESC;
  `;

  const result = await request.query<CandleRow>(query);

  return result.recordset.reverse();
};

