# TraderBot Market View

An interactive React dashboard for visualising candlestick data, technical indicators and executed trades sourced from a local Microsoft SQL Server database.

## Features

- Fetch candlestick data, available symbols and trade history from MSSQL via a lightweight Express API.
- Interactive candlestick chart that mimics exchange visualisations (e.g. OANDA/TradingView) with zooming, panning and crosshair support.
- Volume histogram and configurable exponential moving averages (EMAs) rendered directly on the chart.
- Trade entry/exit markers overlaid on the price action plus a tabular trade summary.
- Symbol and timeframe selection with adjustable candle history depth.

## Project Structure

```
├── client   # Vite + React front-end
└── server   # Express + TypeScript backend API
```

The repository uses npm workspaces so all dependencies can be installed from the project root.

## Prerequisites

- Node.js 18+
- Local Microsoft SQL Server instance populated with candle and trade data.

The backend expects the following table shapes by default (adjust the SQL queries if your schema differs):

```sql
SELECT TOP (n)
  symbol,
  timeframe,
  [timestamp],
  open,
  high,
  low,
  close,
  volume
FROM candles;

SELECT
  id,
  symbol,
  direction,     -- 'LONG' or 'SHORT'
  entry_time,
  exit_time,
  entry_price,
  exit_price,
  size,
  notes
FROM trades;
```

## Getting Started

1. Install dependencies:

   ```bash
   npm install
   ```

2. Configure the backend:

   ```bash
   cd server
   cp env.example .env
   # update the connection string values for your local MSSQL instance
   ```

3. Start both the API and the React dev server:

   ```bash
   npm run dev
   ```

   The workspace dev script runs the Express API on port `5000` with hot reload (via `tsx`) and the Vite front-end on port `5173` with proxying of `/api` requests to the backend.

4. Open the dashboard at http://localhost:5173.

## Environment Variables

| Variable | Description | Default |
|----------|-------------|---------|
| `PORT` | Express server port | `5000` |
| `MSSQL_SERVER` | SQL Server host | — |
| `MSSQL_PORT` | SQL Server port | `1433` |
| `MSSQL_DATABASE` | Database name | — |
| `MSSQL_USER` | SQL Server username | — |
| `MSSQL_PASSWORD` | SQL Server password | — |
| `MSSQL_ENCRYPT` | Enable encryption | `false` |
| `MSSQL_TRUST_CERT` | Trust server certificate (useful for local dev) | `true` |
| `MSSQL_CANDLES_TABLE` | Candle source table | `candles` |
| `MSSQL_TRADES_TABLE` | Trade source table | `trades` |
| `DEFAULT_SYMBOL` | Optional default symbol for UI | first symbol returned |
| `DEFAULT_TIMEFRAME` | Optional default timeframe | `1H` |
| `DEFAULT_LIMIT` | Default candle query limit | `500` |

## Scripts

| Command | Description |
|---------|-------------|
| `npm run dev` | Start both backend and front-end in watch mode |
| `npm run dev:server` | Start only the Express API (`tsx watch`) |
| `npm run dev:client` | Start only the React dev server |
| `npm run build` | Build the React application |
| `npm run lint` | Run front-end linting (via ESLint) |
| `npm run start` | Run the compiled Express API (`node dist/index.js`) |

## Next Steps

- Extend the API to expose additional indicators or aggregate calculations server-side.
- Persist user settings (symbol, timeframes, EMA selections) locally.
- Add authentication if exposing the dashboard beyond a trusted environment.


