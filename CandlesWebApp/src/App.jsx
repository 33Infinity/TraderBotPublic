import React, { useState, useEffect } from 'react'
import CandlestickChart from './CandlestickChart'
import './App.css'

const API_BASE_URL = 'http://localhost:5000/api/candles'
const TRADES_API_BASE_URL = 'http://localhost:5000/api/trades'

function App() {
  const [exchange, setExchange] = useState('')
  const [symbol, setSymbol] = useState('')
  const [candles, setCandles] = useState([])
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState(null)
  const [lastRefresh, setLastRefresh] = useState(null)
  const [viewMode, setViewMode] = useState('chart') // 'chart' or 'table'
  const [movingAverages, setMovingAverages] = useState([
    { enabled: false, period: 5 },
    { enabled: false, period: 10 },
    { enabled: false, period: 20 }
  ])
  const [trades, setTrades] = useState([])
  const [showTrades, setShowTrades] = useState(true)
  const [showVolume, setShowVolume] = useState(true)

  const fetchCandles = async () => {
    if (!exchange || !symbol) {
      setCandles([])
      return
    }

    setLoading(true)
    setError(null)
    
    try {
      // Get candles by exchange and symbol - go back 7 days to ensure we get enough data
      const dateTimeOpen = new Date(Date.now() - 7 * 24 * 60 * 60 * 1000).toISOString().slice(0, 19)
      const response = await fetch(
        `${API_BASE_URL}/exchange/${encodeURIComponent(exchange)}/symbol/${encodeURIComponent(symbol)}?dateTimeOpen=${dateTimeOpen}`
      )
      
      if (!response.ok) {
        if (response.status === 404) {
          setCandles([])
          setError(null)
          setLoading(false)
          return
        }
        throw new Error(`Failed to fetch candles: ${response.statusText}`)
      }
      
      const data = await response.json()
      
      // Log the raw response
      console.log('=== API Response ===')
      console.log('Response status:', response.status)
      console.log('Response OK:', response.ok)
      console.log('Data received:', data)
      console.log('Data type:', Array.isArray(data) ? 'Array' : typeof data)
      console.log('Data length:', Array.isArray(data) ? data.length : 'N/A')
      
      if (Array.isArray(data) && data.length > 0) {
        console.log('First candle sample:', data[0])
        console.log('First candle keys:', Object.keys(data[0]))
        console.log('First candle DateTimeOpen:', data[0].DateTimeOpen, typeof data[0].DateTimeOpen)
        console.log('First candle Opening:', data[0].Opening, typeof data[0].Opening)
      }
      
      // Sort by dateTimeOpen descending (newest first) and take top 60
      const sortedData = Array.isArray(data) ? [...data] : []
      sortedData.sort((a, b) => {
        const dateA = new Date(a.dateTimeOpen || a.DateTimeOpen)
        const dateB = new Date(b.dateTimeOpen || b.DateTimeOpen)
        return dateB - dateA
      })
      
      // Take only the last 60 candles
      const last60 = sortedData.slice(0, 60)
      
      console.log('Processed candles count:', last60.length)
      console.log('Processed candles:', last60)
      console.log('===================')
      
      setCandles(last60)
      setLastRefresh(new Date())
      
      // Fetch trades for the same exchange and symbol
      await fetchTrades(exchange, symbol)
    } catch (err) {
      console.error('=== Error fetching candles ===')
      console.error('Error message:', err.message)
      console.error('Error stack:', err.stack)
      console.error('Full error:', err)
      console.error('=============================')
      setError(err.message)
      setCandles([])
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    fetchCandles()
    
    // Set up auto-refresh every 30 seconds
    const interval = setInterval(() => {
      if (exchange && symbol) {
        fetchCandles()
      }
    }, 30000) // 30 seconds

    return () => clearInterval(interval)
  }, [exchange, symbol])

  const fetchTrades = async (exchange, symbol) => {
    if (!exchange || !symbol) {
      setTrades([])
      return
    }

    try {
      // Get trades from last 7 days
      const startDate = new Date(Date.now() - 7 * 24 * 60 * 60 * 1000).toISOString().slice(0, 19)
      const response = await fetch(
        `${TRADES_API_BASE_URL}/exchange/${encodeURIComponent(exchange)}/symbol/${encodeURIComponent(symbol)}?startDate=${startDate}`
      )
      
      if (response.ok) {
        const data = await response.json()
        console.log('Trades fetched:', data)
        setTrades(Array.isArray(data) ? data : [])
      } else {
        setTrades([])
      }
    } catch (err) {
      console.error('Error fetching trades:', err)
      setTrades([])
    }
  }

  const formatDate = (dateString) => {
    if (!dateString) return ''
    const date = new Date(dateString)
    return date.toLocaleString()
  }

  const formatNumber = (num) => {
    if (num === null || num === undefined) return '-'
    return typeof num === 'number' ? num.toLocaleString('en-US', { 
      minimumFractionDigits: 2, 
      maximumFractionDigits: 8 
    }) : num
  }

  return (
    <div className="app">
      <header className="app-header">
        <h1>Candles Viewer</h1>
        <p className="subtitle">View the last 60 candles for any exchange and symbol</p>
      </header>

      <div className="controls">
        <div className="control-group">
          <label htmlFor="exchange">Exchange:</label>
          <input
            id="exchange"
            type="text"
            value={exchange}
            onChange={(e) => setExchange(e.target.value)}
            placeholder="e.g., Binance"
            className="input-field"
          />
        </div>

        <div className="control-group">
          <label htmlFor="symbol">Symbol:</label>
          <input
            id="symbol"
            type="text"
            value={symbol}
            onChange={(e) => setSymbol(e.target.value)}
            placeholder="e.g., BTCUSDT"
            className="input-field"
          />
        </div>

        <button 
          onClick={fetchCandles} 
          disabled={loading || !exchange || !symbol}
          className="refresh-button"
        >
          {loading ? 'Loading...' : 'Refresh'}
        </button>
      </div>

      {lastRefresh && (
        <div className="last-refresh">
          Last updated: {formatDate(lastRefresh)} (Auto-refresh every 30 seconds)
        </div>
      )}

      {error && (
        <div className="error-message">
          Error: {error}
        </div>
      )}

      {loading && candles.length === 0 && (
        <div className="loading-message">Loading candles...</div>
      )}

      {!loading && candles.length === 0 && exchange && symbol && !error && (
        <div className="no-data">No candles found for {exchange}/{symbol}</div>
      )}

      {candles.length > 0 && (
        <>
          <div className="view-toggle">
            <button
              className={viewMode === 'chart' ? 'active' : ''}
              onClick={() => setViewMode('chart')}
            >
              📈 Chart View
            </button>
            <button
              className={viewMode === 'table' ? 'active' : ''}
              onClick={() => setViewMode('table')}
            >
              📊 Table View
            </button>
          </div>

          {viewMode === 'chart' && (
            <>
              <div className="ma-controls">
                <label className="ma-label">Moving Averages:</label>
                {movingAverages.map((ma, index) => (
                  <div key={index} className="ma-control-item">
                    <input
                      type="checkbox"
                      checked={ma.enabled}
                      onChange={(e) => {
                        const updated = [...movingAverages]
                        updated[index].enabled = e.target.checked
                        setMovingAverages(updated)
                      }}
                      className="ma-checkbox"
                    />
                    <label className="ma-period-label">MA</label>
                    <select
                      value={ma.period}
                      onChange={(e) => {
                        const updated = [...movingAverages]
                        updated[index].period = parseInt(e.target.value)
                        setMovingAverages(updated)
                      }}
                      className="ma-select"
                      disabled={!ma.enabled}
                    >
                      <option value={3}>3</option>
                      <option value={5}>5</option>
                      <option value={8}>8</option>
                      <option value={10}>10</option>
                      <option value={13}>13</option>
                      <option value={20}>20</option>
                      <option value={21}>21</option>
                      <option value={50}>50</option>
                      <option value={100}>100</option>
                      <option value={200}>200</option>
                    </select>
                  </div>
                ))}
              </div>
              <div className="chart-toggles">
                <div className="toggle-item">
                  <label>
                    <input
                      type="checkbox"
                      checked={showVolume}
                      onChange={(e) => setShowVolume(e.target.checked)}
                    />
                    Show Volume
                  </label>
                </div>
                <div className="toggle-item">
                  <label>
                    <input
                      type="checkbox"
                      checked={showTrades}
                      onChange={(e) => setShowTrades(e.target.checked)}
                    />
                    Show Trades (Buy/Sell)
                  </label>
                </div>
              </div>
              <CandlestickChart 
                candles={candles} 
                exchange={exchange} 
                symbol={symbol}
                movingAverages={movingAverages}
                trades={showTrades ? trades : []}
                showVolume={showVolume}
              />
            </>
          )}

          {viewMode === 'table' && (
            <div className="candles-container">
              <div className="candles-header">
                <h2>Last {candles.length} Candles</h2>
              <div className="candles-info">
                Exchange: <strong>{candles[0]?.exchange || candles[0]?.Exchange}</strong> | 
                Symbol: <strong>{candles[0]?.symbol || candles[0]?.Symbol}</strong>
              </div>
              </div>

              <div className="table-container">
                <table className="candles-table">
                  <thead>
                    <tr>
                      <th>Date/Time Open</th>
                      <th>Date/Time Close</th>
                      <th>Open</th>
                      <th>High</th>
                      <th>Low</th>
                      <th>Close</th>
                      <th>Volume</th>
                      <th>Bid</th>
                      <th>Ask</th>
                      <th>Trades</th>
                    </tr>
                  </thead>
                  <tbody>
                {candles.map((candle, index) => {
                  const closing = candle.closing || candle.Closing
                  const opening = candle.opening || candle.Opening
                  return (
                    <tr key={index} className={closing >= opening ? 'bullish' : 'bearish'}>
                      <td>{formatDate(candle.dateTimeOpen || candle.DateTimeOpen)}</td>
                      <td>{formatDate(candle.dateTimeClose || candle.DateTimeClose)}</td>
                      <td>{formatNumber(opening)}</td>
                      <td className="high">{formatNumber(candle.high || candle.High)}</td>
                      <td className="low">{formatNumber(candle.low || candle.Low)}</td>
                      <td>{formatNumber(closing)}</td>
                      <td>{formatNumber(candle.volume || candle.Volume)}</td>
                      <td>{formatNumber(candle.bid || candle.Bid)}</td>
                      <td>{formatNumber(candle.ask || candle.Ask)}</td>
                      <td>{formatNumber(candle.numberOfTrades || candle.NumberOfTrades)}</td>
                    </tr>
                  )
                })}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </>
      )}
    </div>
  )
}

export default App

