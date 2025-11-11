import { Router } from 'express';
import { z } from 'zod';
import { getCandles } from '../repositories/candlesRepository.js';

const candlesQuerySchema = z.object({
  symbol: z.string().min(1, 'symbol is required'),
  timeframe: z.string().optional(),
  from: z
    .string()
    .optional()
    .transform((value) => (value ? new Date(value) : undefined))
    .refine((value) => !value || !Number.isNaN(value.getTime()), {
      message: 'from must be a valid date'
    }),
  to: z
    .string()
    .optional()
    .transform((value) => (value ? new Date(value) : undefined))
    .refine((value) => !value || !Number.isNaN(value.getTime()), {
      message: 'to must be a valid date'
    }),
  limit: z
    .string()
    .optional()
    .transform((value) => (value ? Number.parseInt(value, 10) : undefined))
    .refine((value) => !value || value > 0, {
      message: 'limit must be a positive integer'
    })
});

export const candlesRouter = Router();

candlesRouter.get('/', async (req, res, next) => {
  try {
    const { symbol, timeframe, from, to, limit } = candlesQuerySchema.parse(
      req.query
    );

    const candles = await getCandles({
      symbol,
      timeframe,
      from,
      to,
      limit
    });

    res.json({
      data: candles.map((candle) => ({
        symbol: candle.symbol,
        timeframe: candle.timeframe ?? null,
        timestamp: candle.timestamp.toISOString(),
        open: Number(candle.open),
        high: Number(candle.high),
        low: Number(candle.low),
        close: Number(candle.close),
        volume: candle.volume !== null ? Number(candle.volume) : null
      })),
      meta: {
        count: candles.length
      }
    });
  } catch (error) {
    next(error);
  }
});

