# Candles API

A simple .NET Web API to retrieve candlestick data from the database.

It reads the SQLite database at `$TRADER_DB_PATH` (default: `db/trader.db` in the
repository). To load the bundled history, run this from the repository root:

```bash
python3 db/import_candles.py backtest/data_15m
```

## Running Locally

1. Navigate to the CandlesAPI directory:
   ```bash
   cd CandlesAPI
   ```

2. Restore dependencies and run:
   ```bash
   dotnet restore
   dotnet run
   ```

   Or use the .NET CLI:
   ```bash
   dotnet run --project CandlesAPI.csproj
   ```

3. The API will start at `http://localhost:5000`

4. Open Swagger UI at `http://localhost:5000/swagger` to see all available endpoints

## Available Endpoints

### Get Top Candles
- `GET /api/candles/top/{count?}` - Get top X candles for all symbols (default: 10)

### Get Candles by Symbol
- `GET /api/candles/symbol/{symbol}?count=10` - Get top X candles for a specific symbol

### Get Candles by Exchange and Symbol
- `GET /api/candles/exchange/{exchange}/symbol/{symbol}?dateTimeOpen=2024-01-01T00:00:00` - Get candles with optional start date

### Get Latest Candle
- `GET /api/candles/latest/exchange/{exchange}/symbol/{symbol}` - Get the latest candle for a specific exchange/symbol

### Get Candles by Exchange
- `GET /api/candles/exchange/{exchange}?hours=24&direction=DESC` - Get candles for an exchange within a time range

### Get Candles by Exchange (Minutes)
- `GET /api/candles/exchange/{exchange}/minutes?minutes=60&direction=DESC` - Get candles for an exchange within the last X minutes

## Example Requests

```bash
# Get top 20 candles
curl http://localhost:5000/api/candles/top/20

# Get top 10 candles for BTCUSDT
curl http://localhost:5000/api/candles/symbol/BTCUSDT

# Get latest candle for Binance BTCUSDT
curl http://localhost:5000/api/candles/latest/exchange/Binance/symbol/BTCUSDT

# Get candles for Binance from last 48 hours
curl http://localhost:5000/api/candles/exchange/Binance?hours=48

# Get candles for Binance from last 30 minutes
curl http://localhost:5000/api/candles/exchange/Binance/minutes?minutes=30
```

## Database

The API reads the SQLite file resolved by `DataAccessObject.DatabasePath`:
`$TRADER_DB_PATH` if set, otherwise `db/trader.db` in the repository. The schema
(`db/schema.sql`) is created on first use, so no database server is needed.

