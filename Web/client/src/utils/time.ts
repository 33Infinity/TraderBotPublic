import type { UTCTimestamp } from 'lightweight-charts';

export const toUTCTimestamp = (isoDate: string): UTCTimestamp => {
  const ms = Date.parse(isoDate);

  if (Number.isNaN(ms)) {
    throw new Error(`Invalid date supplied: ${isoDate}`);
  }

  return (ms / 1000) as UTCTimestamp;
};

