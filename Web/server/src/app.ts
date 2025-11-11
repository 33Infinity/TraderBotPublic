import cors from 'cors';
import express from 'express';
import type { Express } from 'express';
import { candlesRouter } from './routes/candles.js';
import { symbolsRouter } from './routes/symbols.js';
import { tradesRouter } from './routes/trades.js';
import { errorHandler, notFound } from './middleware/errorHandler.js';

export const createApp = (): Express => {
  const app = express();

  app.use(cors());
  app.use(express.json());

  app.get('/healthz', (_req, res) => {
    res.json({ status: 'ok' });
  });

  app.use('/api/symbols', symbolsRouter);
  app.use('/api/candles', candlesRouter);
  app.use('/api/trades', tradesRouter);

  app.use(notFound);
  app.use(errorHandler);

  return app;
};

