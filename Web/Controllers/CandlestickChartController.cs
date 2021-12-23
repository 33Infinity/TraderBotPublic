using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Web.Models;

namespace Web.Controllers {
    //[ApiController]
    //[Route("api/[controller]")]
    public class CandlestickChartController : ControllerBase {
        //[HttpGet]
        //[Route("api/[controller]/getcandlesticks")]
       // [AllowAnonymous]
        [HttpGet("~/api/CandlestickChart/getcandlestickchart")]
        [Produces("application/json")]
        public CandlestickChart GetCandlestickChart(int id) {
            var test = id;
            return new CandlestickChart();
            //return (IActionResult)new CandlestickChart();
            //return (IActionResult)"{test:22}";
        }
        //public CandlestickChart Get() {
        //    return new CandlestickChart();
        //}
    }
}
