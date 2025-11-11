import 'dotenv/config';
import { z } from 'zod';

const rawEnv = {
  PORT: process.env.PORT,
  MSSQL_SERVER: process.env.MSSQL_SERVER,
  MSSQL_PORT: process.env.MSSQL_PORT,
  MSSQL_DATABASE: process.env.MSSQL_DATABASE,
  MSSQL_USER: process.env.MSSQL_USER,
  MSSQL_PASSWORD: process.env.MSSQL_PASSWORD,
  MSSQL_INSTANCE: process.env.MSSQL_INSTANCE,
  MSSQL_ENCRYPT: process.env.MSSQL_ENCRYPT,
  MSSQL_TRUST_CERT: process.env.MSSQL_TRUST_CERT,
  MSSQL_CANDLES_TABLE: process.env.MSSQL_CANDLES_TABLE,
  MSSQL_TRADES_TABLE: process.env.MSSQL_TRADES_TABLE,
  DEFAULT_SYMBOL: process.env.DEFAULT_SYMBOL,
  DEFAULT_TIMEFRAME: process.env.DEFAULT_TIMEFRAME,
  DEFAULT_LIMIT: process.env.DEFAULT_LIMIT
};

const envSchema = z.object({
  PORT: z.coerce.number().default(5000),
  MSSQL_SERVER: z.string().min(1, 'MSSQL_SERVER is required'),
  MSSQL_PORT: z.coerce.number().optional(),
  MSSQL_DATABASE: z.string().min(1, 'MSSQL_DATABASE is required'),
  MSSQL_USER: z.string().min(1, 'MSSQL_USER is required'),
  MSSQL_PASSWORD: z.string().min(1, 'MSSQL_PASSWORD is required'),
  MSSQL_INSTANCE: z.string().optional(),
  MSSQL_ENCRYPT: z.coerce.boolean().default(false),
  MSSQL_TRUST_CERT: z.coerce.boolean().default(true),
  MSSQL_CANDLES_TABLE: z.string().default('candles'),
  MSSQL_TRADES_TABLE: z.string().default('trades'),
  DEFAULT_SYMBOL: z.string().optional(),
  DEFAULT_TIMEFRAME: z.string().optional(),
  DEFAULT_LIMIT: z.coerce.number().default(500)
});

export const env = envSchema.parse(rawEnv);

