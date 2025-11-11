import { apiClient } from './client.ts';
import type { TradesResponse } from './types.ts';

export type FetchTradesParams = {
  symbol: string;
  from?: string;
  to?: string;
};

export const fetchTrades = async (
  params: FetchTradesParams
): Promise<TradesResponse> => {
  const response = await apiClient.get<TradesResponse>('/trades', {
    params
  });

  return response.data;
};

