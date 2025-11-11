import { useQuery } from '@tanstack/react-query';
import { fetchCandles } from '@/api/candles.ts';
import type { FetchCandlesParams } from '@/api/candles.ts';
import type { CandlesResponse } from '@/api/types.ts';

export const useCandles = (params: FetchCandlesParams | undefined) =>
  useQuery<CandlesResponse>({
    queryKey: ['candles', params],
    queryFn: async () => {
      if (!params) {
        throw new Error('Missing params');
      }

      return fetchCandles(params);
    },
    enabled: Boolean(params?.symbol),
    refetchOnWindowFocus: false
  });

