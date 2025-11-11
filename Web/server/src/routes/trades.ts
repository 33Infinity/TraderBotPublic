import { Router } from 'express';
import { z } from 'zod';
import { getTrades } from '../repositories/tradesRepository.js';

const tradesQuerySchema = z.object({
  symbol: z.string().min(1, 'symbol is required'),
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
    })
});

export const tradesRouter = Router();

tradesRouter.get('/', async (req, res, next) => {
  try {
    const { symbol, from, to } = tradesQuerySchema.parse(req.query);
    const trades = await getTrades({ symbol, from, to });

    res.json({
      data: trades.map((trade) => ({
        id: trade.id,
        symbol: trade.symbol,
        side: trade.side,
        entryTime: trade.entryTime.toISOString(),
        exitTime: trade.exitTime ? trade.exitTime.toISOString() : null,
        entryPrice: Number(trade.entryPrice),
        exitPrice:
          trade.exitPrice !== null ? Number(trade.exitPrice) : trade.exitPrice,
        size: trade.size ?? null,
        notes: trade.notes ?? null
      })),
      meta: {
        count: trades.length
      }
    });
  } catch (error) {
    next(error);
  }
});

