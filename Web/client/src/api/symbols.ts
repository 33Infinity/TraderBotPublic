import { apiClient } from './client.ts';
import type { SymbolsResponse } from './types.ts';

export const fetchSymbols = async (): Promise<SymbolsResponse> => {
  const response = await apiClient.get<SymbolsResponse>('/symbols');
  return response.data;
};

