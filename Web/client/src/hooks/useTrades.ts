import { useQuery } from '@tanstack/react-query';
import { fetchTrades } from '@/api/trades.ts';
import type { FetchTradesParams } from '@/api/trades.ts';
import type { TradesResponse } from '@/api/types.ts';

export const useTrades = (params: FetchTradesParams | undefined) =>
  useQuery<TradesResponse>({
    queryKey: ['trades', params],
    queryFn: async () => {
      if (!params) {
        throw new Error('Missing params');
      }

      return fetchTrades(params);
    },
    enabled: Boolean(params?.symbol),
    refetchOnWindowFocus: false
  });

