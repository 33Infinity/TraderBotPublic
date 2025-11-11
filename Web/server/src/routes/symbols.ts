import { Router } from 'express';
import { getAvailableSymbols } from '../repositories/candlesRepository.js';
import { env } from '../config/env.js';

export const symbolsRouter = Router();

symbolsRouter.get('/', async (_req, res, next) => {
  try {
    const symbols = await getAvailableSymbols();

    res.json({
      data: symbols,
      meta: {
        defaultSymbol: env.DEFAULT_SYMBOL ?? symbols[0] ?? null,
        defaultTimeframe: env.DEFAULT_TIMEFRAME ?? null,
        count: symbols.length
      }
    });
  } catch (error) {
    next(error);
  }
});

