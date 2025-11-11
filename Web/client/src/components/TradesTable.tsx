import { format } from 'date-fns';
import type { TradeDTO } from '@/api/types.ts';
import './TradesTable.css';

type TradesTableProps = {
  trades: TradeDTO[];
  isLoading?: boolean;
  error?: string | null;
};

const formatDate = (value: string | null) => {
  if (!value) {
    return '—';
  }

  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }

  return format(date, 'yyyy-MM-dd HH:mm');
};

export const TradesTable = ({
  trades,
  isLoading = false,
  error = null
}: TradesTableProps) => {
  if (isLoading) {
    return (
      <div className="trades-card">
        <p>Loading trades…</p>
      </div>
    );
  }

  if (error) {
    return (
      <div className="trades-card trades-card--error">
        <p>{error}</p>
      </div>
    );
  }

  if (!trades.length) {
    return (
      <div className="trades-card trades-card--empty">
        <p>No trades found for this range.</p>
      </div>
    );
  }

  return (
    <div className="trades-card">
      <table>
        <thead>
          <tr>
            <th>ID</th>
            <th>Side</th>
            <th>Entry</th>
            <th>Exit</th>
            <th>Entry Price</th>
            <th>Exit Price</th>
            <th>Size</th>
          </tr>
        </thead>
        <tbody>
          {trades.map((trade) => (
            <tr key={trade.id}>
              <td>{trade.id}</td>
              <td>
                <span
                  className={`badge ${
                    trade.side === 'LONG' ? 'badge--long' : 'badge--short'
                  }`}
                >
                  {trade.side}
                </span>
              </td>
              <td>{formatDate(trade.entryTime)}</td>
              <td>{formatDate(trade.exitTime)}</td>
              <td>{trade.entryPrice.toFixed(4)}</td>
              <td>
                {trade.exitPrice !== null ? trade.exitPrice.toFixed(4) : '—'}
              </td>
              <td>{trade.size ?? '—'}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
};

