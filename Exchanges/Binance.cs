using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Binance.Net;
using Binance.Net.Objects.Spot.MarketStream;
using Trader.Models;

namespace Trader.Exchanges
{
    public class Binance : Exchange
    {
        private BinanceClient Client { get; set; }

        private Binance() {
            Client = new BinanceClient();
        }
        public static Binance AuthenticateNew() {
            return new Binance();
        }
        public override string Name { get; }
        public override List<Address> Addresses { get; }

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            var binanceCoins = await Client.Spot.Market.GetTickersAsync();
            return coins;
        }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy) {

            throw new NotImplementedException();
        }

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new NotImplementedException();
    }
}
