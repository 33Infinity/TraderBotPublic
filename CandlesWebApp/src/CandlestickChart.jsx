import React, { useEffect, useRef } from 'react'
import { createChart, ColorType } from 'lightweight-charts'
import './CandlestickChart.css'

function CandlestickChart({ candles, exchange, symbol }) {
  const chartContainerRef = useRef()
  const chartRef = useRef()
  const candlestickSeriesRef = useRef()
  const volumeSeriesRef = useRef()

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

    // Add volume series
    const volumeSeries = chart.addHistogramSeries({
      color: '#26a69a',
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
          ? 'rgba(38, 166, 154, 0.5)' 
          : 'rgba(239, 83, 80, 0.5)',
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

    // Set data only if we have valid data
    if (candlestickData.length > 0 && volumeData.length > 0) {
      try {
        candlestickSeries.setData(candlestickData)
        volumeSeries.setData(volumeData)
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
  }, [candles])

  if (candles.length === 0) {
    return (
      <div className="chart-container-empty">
        <p>No data to display. Please select an exchange and symbol.</p>
      </div>
    )
  }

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
      <div ref={chartContainerRef} className="chart-container" />
    </div>
  )
}

export default CandlestickChart

