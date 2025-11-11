import { apiClient } from './client.ts';
import type { CandlesResponse } from './types.ts';

export type FetchCandlesParams = {
  symbol: string;
  timeframe?: string;
  from?: string;
  to?: string;
  limit?: number;
};

export const fetchCandles = async (
  params: FetchCandlesParams
): Promise<CandlesResponse> => {
  const response = await apiClient.get<CandlesResponse>('/candles', {
    params
  });

  return response.data;
};

