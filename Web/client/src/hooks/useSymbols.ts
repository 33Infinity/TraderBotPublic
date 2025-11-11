import { useQuery } from '@tanstack/react-query';
import { fetchSymbols } from '@/api/symbols.ts';
import type { SymbolsResponse } from '@/api/types.ts';

export const useSymbols = () =>
  useQuery<SymbolsResponse>({
    queryKey: ['symbols'],
    queryFn: fetchSymbols,
    staleTime: 5 * 60 * 1000
  });

