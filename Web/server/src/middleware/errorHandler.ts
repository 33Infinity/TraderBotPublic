import type { NextFunction, Request, Response } from 'express';
import { ZodError } from 'zod';

type ApiError = Error & {
  status?: number;
  details?: unknown;
};

export const notFound = (_req: Request, res: Response) => {
  res.status(404).json({
    error: 'Not Found'
  });
};

export const errorHandler = (
  err: ApiError,
  _req: Request,
  res: Response,
  _next: NextFunction
) => {
  if (err instanceof ZodError) {
    return res.status(400).json({
      error: 'ValidationError',
      details: err.errors
    });
  }

  const status = err.status ?? 500;

  console.error(err);

  return res.status(status).json({
    error: err.message ?? 'Internal Server Error'
  });
};

