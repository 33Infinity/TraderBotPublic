using DataAccessObjects;
using DataTransfterObjects;
using Microsoft.AspNetCore.Mvc;

namespace CandlesAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TradesController : ControllerBase
{
    private readonly TradeDAO _tradeDAO;

    public TradesController()
    {
        _tradeDAO = new TradeDAO();
    }

    /// <summary>
    /// Get trades by exchange and symbol
    /// </summary>
    /// <param name="exchange">Exchange name</param>
    /// <param name="symbol">Trading pair symbol</param>
    /// <param name="startDate">Optional start date (ISO format)</param>
    /// <returns>List of trades</returns>
    [HttpGet("exchange/{exchange}/symbol/{symbol}")]
    public ActionResult<List<TradeTO>> GetTradesByExchangeSymbol(
        string exchange,
        string symbol,
        [FromQuery] string? startDate = null)
    {
        try
        {
            DateTime? startDateTime = null;
            if (!string.IsNullOrEmpty(startDate))
            {
                if (DateTime.TryParse(startDate, out var parsedDate))
                {
                    startDateTime = parsedDate;
                }
            }
            else
            {
                // Default to last 7 days if no date provided
                startDateTime = DateTime.UtcNow.AddDays(-7);
            }

            var trades = _tradeDAO.GetByExchangeSymbol(exchange, symbol, startDateTime);
            return Ok(trades);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}


