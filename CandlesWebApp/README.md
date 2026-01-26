# Candles Web App

A React application to view the last 60 candles for any exchange and symbol, with auto-refresh every minute.

## Prerequisites

- Node.js (v16 or higher)
- The CandlesAPI backend running on `http://localhost:5000`

## Installation

1. Navigate to the CandlesWebApp directory:
   ```bash
   cd CandlesWebApp
   ```

2. Install dependencies:
   ```bash
   npm install
   ```

## Running the App

1. Make sure the CandlesAPI backend is running on `http://localhost:5000`

2. Start the development server (browser will open automatically):
   ```bash
   npm start
   ```
   
   Or use:
   ```bash
   npm run dev
   ```

3. The browser will automatically open to `http://localhost:3000`

## Debugging in VS Code

1. **Set breakpoints** in your React components (e.g., `App.jsx`, `CandlestickChart.jsx`)
2. **Press `F5`** or go to **Run > Start Debugging**
3. Select **"Launch Chrome against localhost"** from the debug configuration
4. VS Code will:
   - Start the dev server automatically (via pre-launch task)
   - Wait for the server to be ready
   - Launch Chrome with debugging enabled
   - Your breakpoints will work

**Note**: If you get "unable to attach to browser" error:
- Make sure no other Chrome instances are running (close all Chrome windows)
- Try stopping the debugger and starting again
- Check that port 3000 is not already in use

## Features

- **TradingView-Style Candlestick Chart**: Professional candlestick visualization with:
  - OHLC (Open, High, Low, Close) candlesticks
  - Volume bars below the chart
  - Dark theme similar to TradingView
  - Interactive zoom and pan
  - Price scale on the right
  - Time scale on the bottom
- **Table View**: Detailed table view with all candle data
- **Exchange and Symbol Selection**: Enter any exchange name and trading pair symbol
- **Auto-refresh**: Automatically refreshes data every 60 seconds
- **View Toggle**: Switch between Chart View and Table View
- **Visual Indicators**: 
  - Green candlesticks/bars for bullish candles (close > open)
  - Red candlesticks/bars for bearish candles (close < open)
- **Responsive Design**: Works on desktop and mobile devices

## Usage

1. Enter an exchange name (e.g., "Binance")
2. Enter a symbol (e.g., "BTCUSDT")
3. The app will automatically fetch and display the last 60 candles
4. Data refreshes automatically every minute
5. Click "Refresh" to manually update the data

## Building for Production

```bash
npm run build
```

The built files will be in the `dist` directory.

## Development

The app uses:
- **React 18** for the UI
- **Vite** for fast development and building
- **TradingView Lightweight Charts** for professional candlestick visualization
- **Fetch API** for HTTP requests

The app proxies API requests to `http://localhost:5000` during development (configured in `vite.config.js`).

