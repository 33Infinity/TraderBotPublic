import { getPool, sql } from '../db/pool.js';
import { env } from '../config/env.js';

export type TradeRow = {
  id: number;
  symbol: string;
  direction: string;
  entry_time: Date;
  exit_time: Date | null;
  entry_price: number;
  exit_price: number | null;
  size?: number | null;
  notes?: string | null;
};

export type TradesFilters = {
  symbol: string;
  from?: Date;
  to?: Date;
};

export type Trade = {
  id: number;
  symbol: string;
  side: 'LONG' | 'SHORT';
  entryTime: Date;
  exitTime: Date | null;
  entryPrice: number;
  exitPrice: number | null;
  size?: number;
  notes?: string | null;
};

const normalizeTrade = (row: TradeRow): Trade => ({
  id: row.id,
  symbol: row.symbol,
  side: row.direction.toUpperCase() === 'SHORT' ? 'SHORT' : 'LONG',
  entryTime: row.entry_time,
  exitTime: row.exit_time,
  entryPrice: row.entry_price,
  exitPrice: row.exit_price,
  size: row.size ?? undefined,
  notes: row.notes ?? undefined
});

export const getTrades = async (
  filters: TradesFilters
): Promise<Trade[]> => {
  const { symbol, from, to } = filters;
  const pool = await getPool();
  const request = pool.request();

  request.input('symbol', sql.VarChar, symbol);

  if (from) {
    request.input('from', sql.DateTime2, from);
  }

  if (to) {
    request.input('to', sql.DateTime2, to);
  }

  const fromFilter = from ? 'AND entry_time >= @from' : '';
  const toFilter = to ? 'AND entry_time <= @to' : '';

  const query = `
    SELECT
      id,
      symbol,
      direction,
      entry_time,
      exit_time,
      entry_price,
      exit_price,
      size,
      notes
    FROM ${env.MSSQL_TRADES_TABLE}
    WHERE symbol = @symbol
    ${fromFilter}
    ${toFilter}
    ORDER BY entry_time ASC;
  `;

  const result = await request.query<TradeRow>(query);
  return result.recordset.map(normalizeTrade);
};

