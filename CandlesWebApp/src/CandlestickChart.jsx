import React, { useEffect, useRef } from 'react'
import { createChart, ColorType } from 'lightweight-charts'
import './CandlestickChart.css'

function CandlestickChart({ candles, exchange, symbol, movingAverages = [], trades = [], showVolume = true }) {
  const chartContainerRef = useRef()
  const chartRef = useRef()
  const candlestickSeriesRef = useRef()
  const volumeSeriesRef = useRef()
  const maSeriesRefs = useRef([])
  const buyMarkersRef = useRef([])
  const sellMarkersRef = useRef([])

  useEffect(() => {
    if (!chartContainerRef.current || !candles || candles.length === 0) {
      console.log('=== Chart: No candles to display ===')
      console.log('chartContainerRef.current:', chartContainerRef.current)
      console.log('candles:', candles)
      console.log('candles.length:', candles?.length)
      return
    }

    // Debug: log candles received by chart component
    console.log('=== Chart Component Received Candles ===')
    console.log('Candles count:', candles.length)
    console.log('First candle:', candles[0])
    console.log('First candle keys:', candles[0] ? Object.keys(candles[0]) : 'N/A')
    if (candles[0]) {
      console.log('dateTimeOpen:', candles[0].dateTimeOpen || candles[0].DateTimeOpen, typeof (candles[0].dateTimeOpen || candles[0].DateTimeOpen))
      console.log('opening:', candles[0].opening || candles[0].Opening, typeof (candles[0].opening || candles[0].Opening))
      console.log('high:', candles[0].high || candles[0].High, typeof (candles[0].high || candles[0].High))
      console.log('low:', candles[0].low || candles[0].Low, typeof (candles[0].low || candles[0].Low))
      console.log('closing:', candles[0].closing || candles[0].Closing, typeof (candles[0].closing || candles[0].Closing))
    }
    console.log('========================================')

    // Clean up existing chart if it exists
    if (chartRef.current) {
      // Remove volume series if it exists
      if (volumeSeriesRef.current) {
        try {
          chartRef.current.removeSeries(volumeSeriesRef.current)
        } catch (error) {
          console.warn('Error removing volume series:', error)
        }
      }
      
      try {
        chartRef.current.remove()
      } catch (error) {
        // Chart may already be disposed, ignore the error
        console.warn('Chart cleanup warning:', error.message)
      }
      chartRef.current = null
      candlestickSeriesRef.current = null
      volumeSeriesRef.current = null
    }

    // Make sure container still exists before creating chart
    if (!chartContainerRef.current) {
      return
    }

    // Create chart
    let chart
    try {
      chart = createChart(chartContainerRef.current, {
      layout: {
        background: { type: ColorType.Solid, color: '#1e1e1e' },
        textColor: '#d1d5db',
      },
      grid: {
        vertLines: { color: '#2a2a2a' },
        horzLines: { color: '#2a2a2a' },
      },
      width: chartContainerRef.current.clientWidth,
      height: 600,
      timeScale: {
        timeVisible: true,
        secondsVisible: false,
        borderColor: '#485056',
      },
      rightPriceScale: {
        borderColor: '#485056',
      },
      })
    } catch (error) {
      console.error('Error creating chart:', error)
      return
    }

    chartRef.current = chart

    // Add candlestick series
    const candlestickSeries = chart.addCandlestickSeries({
      upColor: '#26a69a',
      downColor: '#ef5350',
      borderVisible: false,
      wickUpColor: '#26a69a',
      wickDownColor: '#ef5350',
      priceFormat: {
        type: 'price',
        precision: 8,
        minMove: 0.00000001,
      },
    })
    candlestickSeriesRef.current = candlestickSeries

    // Add volume series - positioned below candles (only if showVolume is true)
    let volumeSeries = null
    if (showVolume) {
      volumeSeries = chart.addHistogramSeries({
        color: '#3b82f6', // Blue color
        priceFormat: {
          type: 'volume',
        },
        priceScaleId: '',
        scaleMargins: {
          top: 0.8,
          bottom: 0,
        },
      })
      volumeSeriesRef.current = volumeSeries
    } else {
      volumeSeriesRef.current = null
    }

    // Helper function to parse date from various formats
    const parseDate = (dateValue) => {
      if (!dateValue) return null
      
      // If it's already a number (timestamp), convert it
      if (typeof dateValue === 'number') {
        return new Date(dateValue > 1000000000000 ? dateValue : dateValue * 1000)
      }
      
      // Try parsing as string
      if (typeof dateValue === 'string') {
        // Try ISO format first
        let date = new Date(dateValue)
        if (!isNaN(date.getTime())) {
          return date
        }
        
        // Try removing timezone info and parsing
        const cleaned = dateValue.replace(/[TZ]/g, ' ').trim()
        date = new Date(cleaned)
        if (!isNaN(date.getTime())) {
          return date
        }
      }
      
      return null
    }

    // Prepare data - filter and validate candles
    // Support both camelCase (from API) and PascalCase (legacy)
    const validCandles = candles.filter(candle => {
      const dateTimeOpen = candle.dateTimeOpen || candle.DateTimeOpen
      if (!dateTimeOpen) return false
      
      const date = parseDate(dateTimeOpen)
      if (!date || isNaN(date.getTime())) {
        console.warn('Invalid date:', dateTimeOpen, typeof dateTimeOpen)
        return false
      }
      
      const open = parseFloat(candle.opening || candle.Opening)
      const high = parseFloat(candle.high || candle.High)
      const low = parseFloat(candle.low || candle.Low)
      const close = parseFloat(candle.closing || candle.Closing)
      
      if (isNaN(open) || isNaN(high) || isNaN(low) || isNaN(close)) {
        return false
      }
      
      return true
    })

    if (validCandles.length === 0) {
      console.warn('No valid candles found after filtering')
      return
    }

    // Sort by time ascending (oldest first) - required by lightweight-charts
    const sortedCandles = [...validCandles].sort((a, b) => {
      const dateA = parseDate(a.dateTimeOpen || a.DateTimeOpen)
      const dateB = parseDate(b.dateTimeOpen || b.DateTimeOpen)
      if (!dateA || !dateB) return 0
      return dateA.getTime() - dateB.getTime()
    })

    const candlestickData = sortedCandles.map(candle => {
      const dateTimeOpen = candle.dateTimeOpen || candle.DateTimeOpen
      const date = parseDate(dateTimeOpen)
      if (!date) return null
      
      const timestamp = date.getTime() / 1000 // Convert to Unix timestamp (seconds)
      
      if (isNaN(timestamp) || timestamp <= 0) {
        return null
      }
      
      return {
        time: timestamp,
        open: parseFloat(candle.opening || candle.Opening),
        high: parseFloat(candle.high || candle.High),
        low: parseFloat(candle.low || candle.Low),
        close: parseFloat(candle.closing || candle.Closing),
      }
    }).filter(item => item !== null && !isNaN(item.time) && item.time > 0)

    const volumeData = sortedCandles.map(candle => {
      const dateTimeOpen = candle.dateTimeOpen || candle.DateTimeOpen
      const date = parseDate(dateTimeOpen)
      if (!date) return null
      
      const timestamp = date.getTime() / 1000
      
      if (isNaN(timestamp) || timestamp <= 0) {
        return null
      }
      
      const closing = parseFloat(candle.closing || candle.Closing)
      const opening = parseFloat(candle.opening || candle.Opening)
      
      return {
        time: timestamp,
        value: parseFloat(candle.volume || candle.Volume) || 0,
        color: closing >= opening 
          ? 'rgba(59, 130, 246, 0.5)' // Blue for bullish
          : 'rgba(59, 130, 246, 0.3)', // Lighter blue for bearish
      }
    }).filter(item => item !== null && !isNaN(item.time) && item.time > 0)

    if (candlestickData.length === 0 || volumeData.length === 0) {
      console.warn('No valid chart data after processing:', {
        candlestickData: candlestickData.length,
        volumeData: volumeData.length
      })
      return
    }
    
    // Verify data is sorted
    for (let i = 1; i < candlestickData.length; i++) {
      if (candlestickData[i].time < candlestickData[i - 1].time) {
        console.error('Data is not sorted correctly!')
        candlestickData.sort((a, b) => a.time - b.time)
        volumeData.sort((a, b) => a.time - b.time)
        break
      }
    }

    // Calculate and add moving averages
    const calculateMovingAverage = (data, period) => {
      if (data.length < period) return []
      
      const maData = []
      for (let i = period - 1; i < data.length; i++) {
        let sum = 0
        for (let j = i - period + 1; j <= i; j++) {
          sum += data[j].close
        }
        const average = sum / period
        maData.push({
          time: data[i].time,
          value: average
        })
      }
      return maData
    }

    // Remove existing MA series
    maSeriesRefs.current.forEach(series => {
      if (series) {
        try {
          chart.removeSeries(series)
        } catch (error) {
          console.warn('Error removing MA series:', error)
        }
      }
    })
    maSeriesRefs.current = []

    // Add moving average series
    const maColors = ['#ff9800', '#9c27b0', '#00bcd4'] // Orange, Purple, Cyan
    let maIndex = 0
    movingAverages.forEach((ma, index) => {
      if (ma.enabled && ma.period > 0) {
        const maData = calculateMovingAverage(candlestickData, ma.period)
        if (maData.length > 0) {
          try {
            const maSeries = chart.addLineSeries({
              color: maColors[maIndex % maColors.length],
              lineWidth: 2,
              title: '', // Remove title to avoid legend on chart
              priceFormat: {
                type: 'price',
                precision: 8,
                minMove: 0.00000001,
              },
            })
            maSeries.setData(maData)
            maSeriesRefs.current.push(maSeries)
            maIndex++
          } catch (error) {
            console.error(`Error adding MA${ma.period}:`, error)
          }
        }
      }
    })

    // Add buy and sell markers from trades
    if (trades && trades.length > 0 && candlestickSeriesRef.current) {
      const buyMarkers = []
      const sellMarkers = []
      
      trades.forEach(trade => {
        // Buy marker (when purchase date exists)
        if (trade.purchaseDate || trade.PurchaseDate) {
          const purchaseDate = trade.purchaseDate || trade.PurchaseDate
          const date = parseDate(purchaseDate)
          if (date) {
            const timestamp = date.getTime() / 1000
            const price = parseFloat(trade.purchasePrice || trade.PurchasePrice)
            if (!isNaN(timestamp) && timestamp > 0 && !isNaN(price) && price > 0) {
              buyMarkers.push({
                time: timestamp,
                position: 'belowBar',
                color: '#26a69a', // Green for buy
                shape: 'arrowUp',
                text: 'BUY',
                size: 2
              })
            }
          }
        }
        
        // Sell marker (when close date exists)
        if (trade.dateClosed || trade.DateClosed) {
          const closeDate = trade.dateClosed || trade.DateClosed
          const date = parseDate(closeDate)
          if (date) {
            const timestamp = date.getTime() / 1000
            const price = parseFloat(trade.sellPrice || trade.SellPrice)
            if (!isNaN(timestamp) && timestamp > 0 && !isNaN(price) && price > 0) {
              sellMarkers.push({
                time: timestamp,
                position: 'aboveBar',
                color: '#ef5350', // Red for sell
                shape: 'arrowDown',
                text: 'SELL',
                size: 2
              })
            }
          }
        }
      })
      
      // Set markers on candlestick series
      if (buyMarkers.length > 0 || sellMarkers.length > 0) {
        try {
          candlestickSeries.setMarkers([...buyMarkers, ...sellMarkers])
          buyMarkersRef.current = buyMarkers
          sellMarkersRef.current = sellMarkers
        } catch (error) {
          console.error('Error setting trade markers:', error)
        }
      }
    }

    // Set data only if we have valid data
    if (candlestickData.length > 0) {
      try {
        candlestickSeries.setData(candlestickData)
        if (showVolume && volumeSeries && volumeData.length > 0) {
          volumeSeries.setData(volumeData)
        }
      } catch (error) {
        console.error('Error setting chart data:', error)
        console.log('Candlestick data sample:', candlestickData.slice(0, 3))
        console.log('Volume data sample:', volumeData.slice(0, 3))
        return
      }
    } else {
      console.warn('No valid candlestick data to display')
      return
    }

    // Add crosshair tooltip
    chart.subscribeCrosshairMove((param) => {
      if (param.point === undefined || !param.time || param.point.x < 0 || param.point.x > chartContainerRef.current.clientWidth ||
          param.point.y < 0 || param.point.y > chartContainerRef.current.clientHeight) {
        // Hide tooltip when mouse is outside chart
        return
      }

      const candleData = param.seriesData.get(candlestickSeries)
      const volumeDataPoint = param.seriesData.get(volumeSeries)
      
      if (candleData) {
        // Find the corresponding candle from our data
        const timestamp = param.time
        const candle = sortedCandles.find(c => {
          const candleTime = parseDate(c.dateTimeOpen || c.DateTimeOpen)
          return candleTime && Math.abs(candleTime.getTime() / 1000 - timestamp) < 1
        })

        if (candle) {
          // Create or update tooltip
          let tooltip = document.getElementById('chart-tooltip')
          if (!tooltip) {
            tooltip = document.createElement('div')
            tooltip.id = 'chart-tooltip'
            tooltip.style.cssText = `
              position: absolute;
              background: rgba(30, 30, 30, 0.95);
              color: #d1d5db;
              padding: 10px;
              border-radius: 5px;
              font-size: 12px;
              pointer-events: none;
              z-index: 1000;
              border: 1px solid #485056;
              box-shadow: 0 2px 8px rgba(0, 0, 0, 0.3);
            `
            document.body.appendChild(tooltip)
          }

          const date = parseDate(candle.dateTimeOpen || candle.DateTimeOpen)
          const dateStr = date ? date.toLocaleString() : 'N/A'
          const open = parseFloat(candle.opening || candle.Opening).toFixed(8)
          const high = parseFloat(candle.high || candle.High).toFixed(8)
          const low = parseFloat(candle.low || candle.Low).toFixed(8)
          const close = parseFloat(candle.closing || candle.Closing).toFixed(8)
          const volume = parseFloat(candle.volume || candle.Volume).toLocaleString()

          tooltip.innerHTML = `
            <div style="font-weight: 600; margin-bottom: 5px; color: #fff;">${candle.exchange || candle.Exchange} - ${candle.symbol || candle.Symbol}</div>
            <div style="margin-bottom: 3px;">Time: ${dateStr}</div>
            <div style="margin-bottom: 3px;">Open: <span style="color: #d1d5db;">${open}</span></div>
            <div style="margin-bottom: 3px;">High: <span style="color: #26a69a;">${high}</span></div>
            <div style="margin-bottom: 3px;">Low: <span style="color: #ef5350;">${low}</span></div>
            <div style="margin-bottom: 3px;">Close: <span style="color: #d1d5db;">${close}</span></div>
            <div>Volume: <span style="color: #3b82f6;">${volume}</span></div>
          `

          // Position tooltip near cursor
          const rect = chartContainerRef.current.getBoundingClientRect()
          tooltip.style.left = (param.point.x + rect.left + 10) + 'px'
          tooltip.style.top = (param.point.y + rect.top - 10) + 'px'
          tooltip.style.display = 'block'
        }
      } else {
        // Hide tooltip when not over a candle
        const tooltip = document.getElementById('chart-tooltip')
        if (tooltip) {
          tooltip.style.display = 'none'
        }
      }
    })

    // Fit content
    chart.timeScale().fitContent()

    // Handle resize
    const handleResize = () => {
      if (chartContainerRef.current && chartRef.current) {
        chartRef.current.applyOptions({
          width: chartContainerRef.current.clientWidth,
        })
      }
    }

    window.addEventListener('resize', handleResize)

    return () => {
      window.removeEventListener('resize', handleResize)
      
      // Remove tooltip if it exists
      const tooltip = document.getElementById('chart-tooltip')
      if (tooltip) {
        tooltip.remove()
      }
      
      // Clean up MA series
      maSeriesRefs.current.forEach(series => {
        if (series && chartRef.current) {
          try {
            chartRef.current.removeSeries(series)
          } catch (error) {
            console.warn('Error removing MA series in cleanup:', error)
          }
        }
      })
      maSeriesRefs.current = []
      
      // Clean up volume series if it exists
      if (volumeSeriesRef.current && chartRef.current) {
        try {
          chartRef.current.removeSeries(volumeSeriesRef.current)
        } catch (error) {
          console.warn('Error removing volume series in cleanup:', error)
        }
      }
      
      if (chartRef.current) {
        try {
          chartRef.current.remove()
        } catch (error) {
          // Chart may already be disposed, ignore the error
          console.warn('Chart cleanup warning in useEffect cleanup:', error.message)
        }
        chartRef.current = null
        candlestickSeriesRef.current = null
        volumeSeriesRef.current = null
      }
    }
  }, [candles, movingAverages, trades, showVolume])

  if (candles.length === 0) {
    return (
      <div className="chart-container-empty">
        <p>No data to display. Please select an exchange and symbol.</p>
      </div>
    )
  }

  // Get enabled moving averages for legend
  const enabledMAs = movingAverages.filter(ma => ma.enabled && ma.period > 0)
  const maColors = ['#ff9800', '#9c27b0', '#00bcd4'] // Orange, Purple, Cyan

  return (
    <div className="chart-wrapper">
      <div className="chart-header">
        <h3>{exchange} - {symbol}</h3>
        <div className="chart-info">
          <span className="info-item">
            <span className="info-label">Candles:</span> {candles.length}
          </span>
          {candles.length > 0 && (
            <>
              <span className="info-item">
                <span className="info-label">Latest:</span> {parseFloat(candles[0].closing || candles[0].Closing).toFixed(8)}
              </span>
              <span className="info-item">
                <span className="info-label">High:</span> 
                <span className="high-value"> {parseFloat(candles[0].high || candles[0].High).toFixed(8)}</span>
              </span>
              <span className="info-item">
                <span className="info-label">Low:</span> 
                <span className="low-value"> {parseFloat(candles[0].low || candles[0].Low).toFixed(8)}</span>
              </span>
            </>
          )}
        </div>
      </div>
      {enabledMAs.length > 0 && (
        <div className="ma-legend">
          <span className="ma-legend-label">Moving Averages:</span>
          {enabledMAs.map((ma, index) => (
            <div key={index} className="ma-legend-item">
              <span 
                className="ma-legend-color" 
                style={{ backgroundColor: maColors[index % maColors.length] }}
              ></span>
              <span className="ma-legend-text">MA{ma.period}</span>
            </div>
          ))}
        </div>
      )}
      <div ref={chartContainerRef} className="chart-container" />
    </div>
  )
}

export default CandlestickChart

