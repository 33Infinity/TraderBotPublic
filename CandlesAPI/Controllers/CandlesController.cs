using DataAccessObjects;
using DataTransfterObjects;
using Microsoft.AspNetCore.Mvc;

namespace CandlesAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CandlesController : ControllerBase
{
    private readonly CandlestickDAO _candlestickDAO;

    public CandlesController()
    {
        _candlestickDAO = new CandlestickDAO();
    }

    /// <summary>
    /// Get top X candles for all symbols
    /// </summary>
    /// <param name="count">Number of candles to return per symbol (default: 10)</param>
    /// <returns>List of candlesticks</returns>
    [HttpGet("top/{count?}")]
    public ActionResult<List<CandlestickTO>> GetTopCandles(int count = 10)
    {
        try
        {
            var candles = _candlestickDAO.GetTopX(count);
            return Ok(candles);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get top X candles for a specific symbol
    /// </summary>
    /// <param name="symbol">Trading pair symbol (e.g., BTCUSDT)</param>
    /// <param name="count">Number of candles to return (default: 10)</param>
    /// <returns>List of candlesticks</returns>
    [HttpGet("symbol/{symbol}")]
    public ActionResult<List<CandlestickTO>> GetCandlesBySymbol(string symbol, [FromQuery] int count = 10)
    {
        try
        {
            var candles = _candlestickDAO.GetTopX(count, symbol);
            return Ok(candles);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get candles by exchange and symbol
    /// </summary>
    /// <param name="exchange">Exchange name</param>
    /// <param name="symbol">Trading pair symbol</param>
    /// <param name="dateTimeOpen">Start date/time (ISO format)</param>
    /// <returns>List of candlesticks</returns>
    [HttpGet("exchange/{exchange}/symbol/{symbol}")]
    public ActionResult<List<CandlestickTO>> GetCandlesByExchangeSymbol(
        string exchange, 
        string symbol, 
        [FromQuery] string? dateTimeOpen = null)
    {
        try
        {
            var startDate = dateTimeOpen ?? DateTime.UtcNow.AddDays(-7).ToString("yyyy-MM-ddTHH:mm:ss");
            var candles = _candlestickDAO.GetByExchangeSymbol(exchange, symbol, startDate);
            return Ok(candles);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get latest candle for a specific exchange and symbol
    /// </summary>
    /// <param name="exchange">Exchange name</param>
    /// <param name="symbol">Trading pair symbol</param>
    /// <returns>Latest candlestick</returns>
    [HttpGet("latest/exchange/{exchange}/symbol/{symbol}")]
    public ActionResult<CandlestickTO> GetLatestCandle(string exchange, string symbol)
    {
        try
        {
            var candle = _candlestickDAO.GetLatestByExchangeSymbol(exchange, symbol);
            if (candle == null)
            {
                return NotFound(new { message = $"No candles found for {exchange}/{symbol}" });
            }
            return Ok(candle);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get candles by exchange within a time range
    /// </summary>
    /// <param name="exchange">Exchange name</param>
    /// <param name="hours">Number of hours to look back (default: 24)</param>
    /// <param name="direction">Sort direction: ASC or DESC (default: DESC)</param>
    /// <returns>List of candlesticks</returns>
    [HttpGet("exchange/{exchange}")]
    public ActionResult<List<CandlestickTO>> GetCandlesByExchange(
        string exchange, 
        [FromQuery] int hours = 24, 
        [FromQuery] string direction = "DESC")
    {
        try
        {
            var candles = _candlestickDAO.GetAllOrderedByInsert(direction, exchange, hours);
            return Ok(candles);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Get candles by exchange within the last X minutes
    /// </summary>
    /// <param name="exchange">Exchange name</param>
    /// <param name="minutes">Number of minutes to look back (default: 60)</param>
    /// <param name="direction">Sort direction: ASC or DESC (default: DESC)</param>
    /// <returns>List of candlesticks</returns>
    [HttpGet("exchange/{exchange}/minutes")]
    public ActionResult<List<CandlestickTO>> GetCandlesByExchangeMinutes(
        string exchange, 
        [FromQuery] int minutes = 60, 
        [FromQuery] string direction = "DESC")
    {
        try
        {
            var candles = _candlestickDAO.GetAllOrderedByInsertMinutes(direction, exchange, minutes);
            return Ok(candles);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

