using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using BinanceExchange.API.Client;
using BinanceExchange.API.Enums;
using BinanceExchange.API.Extensions;
using BinanceExchange.API.Models.Request;
using BinanceExchange.API.Models.Response;
//using Trader.Models;
//using Trader.Models.Binance;
using Trader.Storage;
using Trader.Utils;
using BusinessObjects;

namespace Trader.Exchanges {
    public class Binance : Exchange {
        private const string EXCHANGE_NAME = "Binance";
        private BinanceClient Client { get; }
        private string Key { get; }
        private string Secret { get; }
        public string Symbol { get; }
        public override string Name => EXCHANGE_NAME;
        //public override List<Address> Addresses { get; }

        private Binance(string aKey, string aSecret, string aSymbol) {
            Key = aKey;
            Secret = aSecret;
            Client = new BinanceClient(new ClientConfiguration {
                ApiKey = Key,
                SecretKey = Secret
            });
            Symbol = aSymbol;
        }

        //public override async Task<List<TriangularPair>> GetTriangularPairs() {
        //    //var blah = await Client.GetDailyTicker("LTCBTC");
        //    //var blah1 = await Client.GetOrderBook("LTCBTC");
        //    //var blah2 = await Client.GetSymbolOrderBookTicker();
        //    //var balances = await Client.GetAccountInformation();
        //    //var ltc = balances?.Balances?.Find(eachBalance => eachBalance.Asset == "LTC");
        //    //var btc = balances?.Balances?.Find(eachBalance => eachBalance.Asset == "BTC");
        //    //var usd = balances?.Balances?.Find(eachBalance => eachBalance.Asset == "USD");
        //    //var bch = balances?.Balances?.Find(eachBalance => eachBalance.Asset == "BCH");
        //    //var usdt = balances?.Balances?.Find(eachBalance => eachBalance.Asset == "USDT");
        //    var triangularPairs = new List<TriangularPair>();
        //    //var ckRequest = new GetKlinesCandlesticksRequest();
        //    //ckRequest.Symbol = "BTCUSD";
        //    //ckRequest.Interval = KlineInterval.FiveMinutes;
        //    //var test = await Client.GetKlinesCandlesticks(ckRequest);
        //    //var marketData = await Client.GetAllPrices();
        //    //var test1 = await Client.GetSymbolsPriceTicker();
        //    //var test2 = await Client.GetDailyTicker("LTCBTC");
        //    //BuildTriangleRelationships(marketData);
        //    var existingTriangleRelationships = SqlHelper.FindWhere<Triangle>(new[] {"*"}, new[] {Clause.New("Exchange", EXCHANGE_NAME, Operators.ComparisonOperators.Equal, Operators.LogicalOperators.And), Clause.New("Symbol", Symbol, Operators.ComparisonOperators.Equal)});
        //    var tickerDataDictionary = new Dictionary<string, SymbolPriceChangeTickerResponse>();
        //    foreach (var triangleRelationShip in existingTriangleRelationships) {
        //        var firstPair = tickerDataDictionary.ContainsKey(triangleRelationShip.FirstPair) ? tickerDataDictionary[triangleRelationShip.FirstPair] : null;
        //        if (firstPair == null) {
        //            firstPair = await Client.GetDailyTicker(triangleRelationShip.FirstPair);
        //            tickerDataDictionary[triangleRelationShip.FirstPair] = firstPair;
        //        }
        //        if (firstPair == null || firstPair.LastPrice == 0) continue;
        //        var coin1 = Coin.New(EXCHANGE_NAME, triangleRelationShip.FirstPair, triangleRelationShip.FirstPair, true, firstPair.LastPrice, firstPair.BidPrice, firstPair.AskPrice);

        //        var secondPair = tickerDataDictionary.ContainsKey(triangleRelationShip.SecondPair) ? tickerDataDictionary[triangleRelationShip.SecondPair] : null;
        //        if (secondPair == null) {
        //            secondPair = await Client.GetDailyTicker(triangleRelationShip.SecondPair);
        //            tickerDataDictionary[triangleRelationShip.SecondPair] = secondPair;
        //        }
        //        if (secondPair == null || secondPair.LastPrice == 0) continue;
        //        var coin2 = Coin.New(EXCHANGE_NAME, triangleRelationShip.SecondPair, triangleRelationShip.SecondPair, true, secondPair.LastPrice, secondPair.BidPrice, secondPair.AskPrice);

        //        var thirdPair = tickerDataDictionary.ContainsKey(triangleRelationShip.ThirdPair) ? tickerDataDictionary[triangleRelationShip.ThirdPair] : null;
        //        if (thirdPair == null) {
        //            thirdPair = await Client.GetDailyTicker(triangleRelationShip.ThirdPair);
        //            tickerDataDictionary[triangleRelationShip.ThirdPair] = thirdPair;
        //        }
        //        if (thirdPair == null || thirdPair.LastPrice == 0) continue;
        //        var coin3 = Coin.New(EXCHANGE_NAME, triangleRelationShip.ThirdPair, triangleRelationShip.ThirdPair, true, thirdPair.LastPrice, thirdPair.BidPrice, thirdPair.AskPrice);

        //        triangularPairs.Add(TriangularPair.New(coin1, coin2, coin3));
        //    }
        //    return triangularPairs;
        //}

        public static async Task<Binance> AuthenticateNew(string aUsername, string aSymbol) {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new Binance(auth.ApiKey, auth.ApiSecret, aSymbol);
            Console.WriteLine("Enter Binance Key");
            var key = Console.ReadLine();
            Console.WriteLine("Enter Binance Secret");
            var secret = Console.ReadLine();
            auth = AuthBO.New(EXCHANGE_NAME, aUsername, key, secret, "", aSymbol, "", "");
            auth.Save();
            return new Binance(key, secret, aSymbol);
        }

        public override async Task<CandlestickChartBO> GetCandleStickData(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            var candlesticks = await GetCandleSticks(aSymbol, aStartTime, anIntervalInMinutes, aPrecision);
            return CandlestickChartBO.New(aSymbol, candlesticks, aPrecision, anIntervalInMinutes);
        }

        public override async Task<List<CandlestickBO>> GetCandleSticks(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            List<KlineCandleStickResponse> apiCandleStickData = new List<KlineCandleStickResponse>();
            try {
                var candlestickRequest = new GetKlinesCandlesticksRequest {
                    Symbol = aSymbol,
                    Interval = MapKlineInterval(anIntervalInMinutes),
                };
                if (aStartTime != null) candlestickRequest.StartTime = aStartTime;
                apiCandleStickData = await Client.GetKlinesCandlesticks(candlestickRequest);
                var orderBookData = await Client.GetSymbolOrderBookTicker(aSymbol);
                apiCandleStickData.Remove(apiCandleStickData[^1]);
                return apiCandleStickData.Select(apiCandleStick => CandlestickBO.New(Name, aSymbol, apiCandleStick.OpenTime, apiCandleStick.CloseTime,
                    apiCandleStick.Open.ToDouble(), apiCandleStick.Close.ToDouble(), apiCandleStick.Low.ToDouble(), apiCandleStick.High.ToDouble(), apiCandleStick.Volume.ToDouble(),
                    orderBookData.BidPrice.ToDouble(), orderBookData.AskPrice.ToDouble(), apiCandleStick.NumberOfTrades, apiCandleStick.TakerBuyBaseAssetVolume.ToDouble())).ToList();
            }
            catch (Exception ex) {
                return new List<CandlestickBO>();
            }
        }

        private KlineInterval MapKlineInterval(int anInterval) {
            if (anInterval == Static.CandlestickInterval.ONEMINUTE) return KlineInterval.OneMinute;
            if (anInterval == Static.CandlestickInterval.FIVEMINUTE) return KlineInterval.FiveMinutes;
            if (anInterval == Static.CandlestickInterval.FIFTEENMINUTE) return KlineInterval.FifteenMinutes;
            if (anInterval == Static.CandlestickInterval.ONEHOUR) return KlineInterval.OneHour;
            return KlineInterval.FiveMinutes;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var balances = await Client.GetAccountInformation();
            var balance = balances?.Balances?.Find(eachBalance => eachBalance.Asset == aCurrency);
            return balance?.Free ?? 0;
        }

        public override async Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) {
            try {
                var price = await Client.GetPrice(aSymbol);
                return price.Price;
            } catch {
                return 0;
            }
        }

        public override async Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            var customErrorMessage = "";
            try {
                var currencyToCalculate = isBuy ? aToCurrency : aFromCurrency;
                var calculatedAmount = anAmount > 0 ? anAmount : await GetCurrentBalance(currencyToCalculate);
                if (calculatedAmount == 0) return false;
                //Console.WriteLine($"Current balance of {currencyToCalculate} = {calculatedAmount}");
                var orderRequest = new CreateOrderRequest();
                var symbol = string.Concat(aFromCurrency, aToCurrency);
                orderRequest.Type = OrderType.Market;
                orderRequest.Symbol = symbol;
                if (isBuy) orderRequest.QuoteOrderQty = calculatedAmount;
                else orderRequest.Quantity = GetCalculatedQuantity(symbol, calculatedAmount, aPrecision);
                orderRequest.Side = isBuy ? OrderSide.Buy : OrderSide.Sell;
                var buySellText = isBuy ? "buy" : "sell";
                //Console.WriteLine($"Performing {buySellText} on {symbol} for {calculatedAmount}");
                var serverTime = await Client.GetServerTime();
                if (isTestMode) {
                    customErrorMessage = $"Test on {buySellText} on {symbol} for {calculatedAmount} failed";
                    var testOrder = await Client.CreateTestOrder(orderRequest, serverTime.ServerTime.ConvertToUnixTime().ToString());
                    Console.WriteLine("Test Order response = " + testOrder);
                    Console.WriteLine($"Test on {buySellText} on {symbol} for {calculatedAmount} succeeded");
                } else {
                    var response = await Client.CreateOrder(orderRequest, serverTime.ServerTime.ConvertToUnixTime().ToString());
                    Console.WriteLine("Transaction Success");
                    //StoreConversion(response.OrderId, aFromCurrency, aToCurrency, calculatedAmount, anActionId, orderRequest.ToJsonString(), response.ToJsonString());
                }
            } catch (Exception ex) {
                if (customErrorMessage != "") Console.WriteLine(customErrorMessage);
                Console.WriteLine("Error occurred " + ex.Message);
                return false;
            }
            return true;
        }

        private decimal GetCalculatedQuantity(string aSymbol, decimal anAmount, int aPrecision) {
            if (aPrecision == 0) return (int)Math.Truncate(anAmount);
            var precisionAmount = Math.Pow(10, aPrecision);
            if (aPrecision > 0) return Math.Truncate(anAmount * precisionAmount.ToDecimal()) / precisionAmount.ToDecimal();
            //if(aSymbol == "LTCBTC") ret = return Math.Truncate(anAmount * 100) / 100;
            //if (aSymbol == "BCHBTC") ret= Math.Truncate(anAmount * 1000) / 1000;
            return Math.Truncate(anAmount * 10000) / 10000;
        }

        //private void BuildTriangleRelationships(List<SymbolPriceResponse> someMarketData) {
        //    var existingTriangleRelationships = SqlHelper.FindWhere<Triangle>(new[] {"row_id"}, new[] {Clause.New("Exchange", EXCHANGE_NAME, Operators.ComparisonOperators.Equal)}).Count > 0;
        //    if (existingTriangleRelationships) return;
        //    Console.WriteLine("Building triangle relationships");
        //    //var pairs = someMarketData.Data.Select(data => data.Symbol).ToList();
        //    var pairs = someMarketData.Select(data => data.Symbol).ToList();
        //    var potentialStepOnePairs = pairs.Select(eachPair => {
        //        if (eachPair.StartsWith(Symbol) || eachPair.EndsWith(Symbol)) return eachPair;
        //        return null;
        //    }).Where(eachPair => eachPair != null).ToList();
        //    if (potentialStepOnePairs.Count == 0) return;
        //    foreach (var firstPair in potentialStepOnePairs) {
        //        var secondSymbol = firstPair.StartsWith(Symbol) ? firstPair.Substring(Symbol.Length, firstPair.Length - Symbol.Length) : firstPair.Substring(0, firstPair.Length - Symbol.Length);
        //        var potentialStep2Pairs = pairs.Select(eachPair => {
        //            if ((eachPair.StartsWith(secondSymbol) || eachPair.EndsWith(secondSymbol)) && !eachPair.Contains(Symbol)) return eachPair;
        //            return null;
        //        }).Where(eachPair => eachPair != null).ToList();
        //        if (potentialStep2Pairs.Count == 0) continue;
        //        foreach (var secondPair in potentialStep2Pairs) {
        //            var thirdSymbol = secondPair.StartsWith(secondSymbol) ? secondPair.Substring(secondSymbol.Length, secondPair.Length - secondSymbol.Length) : secondPair.Substring(0, secondPair.Length - secondSymbol.Length);
        //            var thirdPair = pairs.Find(eachPair => eachPair.StartsWith(Symbol) && eachPair.EndsWith(thirdSymbol) || eachPair.StartsWith(thirdSymbol) && eachPair.EndsWith(Symbol));
        //            if (thirdPair != null) {
        //                var triangle = new Triangle {
        //                    Exchange = EXCHANGE_NAME,
        //                    Symbol = Symbol,
        //                    FirstPair = firstPair,
        //                    SecondPair = secondPair,
        //                    ThirdPair = thirdPair
        //                };
        //                var task = Task.Run(async () => await ValidPair(triangle));
        //                var result = task.Result;
        //                if (result) SqlHelper.Insert(triangle);
        //            }
        //        }
        //    }
        //}

        //private async Task<bool> ValidPair(Triangle aTriangle) {
        //    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(Symbol, aTriangle.FirstPair);
        //    var valid = await TestPair(Symbol, fromToCurrency);
        //    if (!valid) return false;

        //    var secondSymbol = fromToCurrency.ToCurrency == Symbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
        //    fromToCurrency = CurrencyUtil.ParseFromToCurrency(secondSymbol, aTriangle.SecondPair);
        //    valid = await TestPair(secondSymbol, fromToCurrency);
        //    if (!valid) return false;

        //    var thirdSymbol = fromToCurrency.ToCurrency == secondSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
        //    fromToCurrency = CurrencyUtil.ParseFromToCurrency(thirdSymbol, aTriangle.SecondPair);
        //    valid = await TestPair(thirdSymbol, fromToCurrency);
        //    if (!valid) return false;

        //    return true;
        //}

        //private async Task<bool> TestPair(string aSymbol, FromToCurrency aFromToCurrency) {
        //    var success = await Convert(aFromToCurrency.FromCurrency, aFromToCurrency.ToCurrency, 1, Guid.Empty, aFromToCurrency.ToCurrency == aSymbol, true, 0);
        //    return success;
        //}
    }
}