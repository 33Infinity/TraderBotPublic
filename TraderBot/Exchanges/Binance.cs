using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BinanceExchange.API.Client;
using BinanceExchange.API.Enums;
using BinanceExchange.API.Extensions;
using BinanceExchange.API.Models.Request;
using BinanceExchange.API.Models.Response;
using Trader.Models;
using Trader.Models.Binance;
using Trader.Storage;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Binance : Exchange {
        private const string EXCHANGE_NAME = "Binance";
        private BinanceClient Client { get; }
        private string Key { get; }
        private string Secret { get; }
        public string Symbol { get; }
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        private Binance(string aKey, string aSecret, string aSymbol) {
            Key = aKey;
            Secret = aSecret;
            Client = new BinanceClient(new ClientConfiguration {
                ApiKey = Key,
                SecretKey = Secret
            });
            Symbol = aSymbol;
        }

        public override async Task<List<TriangularPair>> GetTriangularPairs() {
            var triangularPairs = new List<TriangularPair>();
            var marketData = await Client.GetAllPrices();
            BuildTriangleRelationships(marketData);
            var existingTriangleRelationships = SqlHelper.FindWhere<Triangle>(new[] {"*"}, new[] {Clause.New("Exchange", EXCHANGE_NAME, Operators.ComparisonOperators.Equal, Operators.LogicalOperators.And), Clause.New("Symbol", Symbol, Operators.ComparisonOperators.Equal)});
            foreach (var triangleRelationShip in existingTriangleRelationships) {
                var coin1Data = marketData.First(eachData => eachData.Symbol == triangleRelationShip.FirstPair);
                if (coin1Data == null || coin1Data.Price == 0) continue;
                var coin1 = Coin.New(EXCHANGE_NAME, coin1Data.Symbol, coin1Data.Symbol, true, coin1Data.Price, coin1Data.Price, coin1Data.Price);
                var coin2Data = marketData.First(eachData => eachData.Symbol == triangleRelationShip.SecondPair);
                if (coin2Data == null || coin2Data.Price == 0) continue;
                var coin2 = Coin.New(EXCHANGE_NAME, coin2Data.Symbol, coin2Data.Symbol, true, coin2Data.Price, coin2Data.Price, coin2Data.Price);
                var coin3Data = marketData.First(eachData => eachData.Symbol == triangleRelationShip.ThirdPair);
                if (coin3Data == null || coin3Data.Price == 0) continue;
                var coin3 = Coin.New(EXCHANGE_NAME, coin3Data.Symbol, coin3Data.Symbol, true, coin3Data.Price, coin3Data.Price, coin3Data.Price);
                triangularPairs.Add(TriangularPair.New(coin1, coin2, coin3));
            }
            return triangularPairs;
        }

        public static async Task<Binance> AuthenticateNew(string aSymbol) {
            var auth = SqlHelper.Select<BinanceAuth>().FirstOrDefault();
            if (auth != null) return new Binance(auth.Key, auth.Secret, aSymbol);
            var newAuth = new BinanceAuth();
            Console.WriteLine("Enter Binance Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Binance Secret");
            newAuth.Secret = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Binance(newAuth.Key, newAuth.Secret, aSymbol);
        }

        public override async Task<List<Coin>> GetCoins() => throw new NotImplementedException();

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var balances = await Client.GetAccountInformation();
            var balance = balances?.Balances?.Find(eachBalance => eachBalance.Asset == aCurrency);
            return balance?.Free ?? 0;
        }

        public override async Task<decimal> GetSymbolPrice(string aSymbol) {
            var price = await Client.GetPrice(aSymbol);
            return price.Price;
        }

        public override async Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int retryAttempt = 0) {
            const int retry_threshold = 5;
            var customErrorMessage = "";
            decimal calculatedAmount = 0;
            try {
                var orderRequest = new CreateOrderRequest();
                var symbol = string.Concat(aFromCurrency, aToCurrency);
                calculatedAmount = decimal.Multiply(anAmount, (decimal).9995);
                calculatedAmount = Math.Truncate(calculatedAmount * 10000) / 10000;
                orderRequest.Type = OrderType.Market;
                orderRequest.Symbol = symbol;
                if (isBuy) {
                    orderRequest.QuoteOrderQty = calculatedAmount;
                } else {
                    orderRequest.Quantity = calculatedAmount;
                }
                orderRequest.Side = isBuy ? OrderSide.Buy : OrderSide.Sell;
                var buySellText = isBuy ? "buy" : "sell";
                Console.WriteLine($"Performing {buySellText} on {symbol} for {calculatedAmount}");
                var serverTime = await Client.GetServerTime();
                if (isTestMode) {
                    customErrorMessage = $"Test on {buySellText} on {symbol} for {calculatedAmount} failed";
                    var testOrder = await Client.CreateTestOrder(orderRequest, serverTime.ServerTime.ConvertToUnixTime().ToString());
                    Console.WriteLine("Test Order response = " + testOrder);
                    Console.WriteLine($"Test on {buySellText} on {symbol} for {calculatedAmount} succeeded");
                } else {
                    var response = await Client.CreateOrder(orderRequest, serverTime.ServerTime.ConvertToUnixTime().ToString());
                    Console.WriteLine("Transaction Success");
                    StoreConversion(response.OrderId, aFromCurrency, aToCurrency, calculatedAmount, anActionId);
                }
            } catch (Exception ex) {
                if (retryAttempt < retry_threshold) {
                    retryAttempt++;
                    Console.WriteLine("Transaction failed retry attemp " + retryAttempt);
                    ThreadingUtil.WaitXSeconds(10);
                    await Convert(aFromCurrency, aToCurrency, calculatedAmount, anActionId, isBuy, isTestMode, retryAttempt);
                } else {
                    if (customErrorMessage != "") Console.WriteLine(customErrorMessage);
                    Console.WriteLine("Error occurred " + ex.Message);
                    return false;
                }
            }
            return true;
        }

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new NotImplementedException();

        private void BuildTriangleRelationships(List<SymbolPriceResponse> someMarketData) {
            var existingTriangleRelationships = SqlHelper.FindWhere<Triangle>(new[] {"row_id"}, new[] {Clause.New("Exchange", EXCHANGE_NAME, Operators.ComparisonOperators.Equal)}).Count > 0;
            if (existingTriangleRelationships) return;
            Console.WriteLine("Building triangle relationships");
            //var pairs = someMarketData.Data.Select(data => data.Symbol).ToList();
            var pairs = someMarketData.Select(data => data.Symbol).ToList();
            var potentialStepOnePairs = pairs.Select(eachPair => {
                if (eachPair.StartsWith(Symbol) || eachPair.EndsWith(Symbol)) return eachPair;
                return null;
            }).Where(eachPair => eachPair != null).ToList();
            if (potentialStepOnePairs.Count == 0) return;
            foreach (var firstPair in potentialStepOnePairs) {
                var secondSymbol = firstPair.StartsWith(Symbol) ? firstPair.Substring(Symbol.Length, firstPair.Length - Symbol.Length) : firstPair.Substring(0, firstPair.Length - Symbol.Length);
                var potentialStep2Pairs = pairs.Select(eachPair => {
                    if ((eachPair.StartsWith(secondSymbol) || eachPair.EndsWith(secondSymbol)) && !eachPair.Contains(Symbol)) return eachPair;
                    return null;
                }).Where(eachPair => eachPair != null).ToList();
                if (potentialStep2Pairs.Count == 0) continue;
                foreach (var secondPair in potentialStep2Pairs) {
                    var thirdSymbol = secondPair.StartsWith(secondSymbol) ? secondPair.Substring(secondSymbol.Length, secondPair.Length - secondSymbol.Length) : secondPair.Substring(0, secondPair.Length - secondSymbol.Length);
                    var thirdPair = pairs.Find(eachPair => eachPair.StartsWith(Symbol) && eachPair.EndsWith(thirdSymbol) || eachPair.StartsWith(thirdSymbol) && eachPair.EndsWith(Symbol));
                    if (thirdPair != null) {
                        var triangle = new Triangle {
                            Exchange = EXCHANGE_NAME,
                            Symbol = Symbol,
                            FirstPair = firstPair,
                            SecondPair = secondPair,
                            ThirdPair = thirdPair
                        };
                        var task = Task.Run(async () => await ValidPair(triangle));
                        var result = task.Result;
                        if (result) SqlHelper.Insert(triangle);
                    }
                }
            }
        }

        private async Task<bool> ValidPair(Triangle aTriangle) {
            var fromToCurrency = CurrencyUtil.ParseFromToCurrency(Symbol, aTriangle.FirstPair);
            var valid = await TestPair(Symbol, fromToCurrency);
            if (!valid) return false;

            var secondSymbol = fromToCurrency.ToCurrency == Symbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(secondSymbol, aTriangle.SecondPair);
            valid = await TestPair(secondSymbol, fromToCurrency);
            if (!valid) return false;

            var thirdSymbol = fromToCurrency.ToCurrency == secondSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(thirdSymbol, aTriangle.SecondPair);
            valid = await TestPair(thirdSymbol, fromToCurrency);
            if (!valid) return false;

            return true;
        }

        private async Task<bool> TestPair(string aSymbol, FromToCurrency aFromToCurrency) {
            var success = await Convert(aFromToCurrency.FromCurrency, aFromToCurrency.ToCurrency, 1, Guid.Empty, aFromToCurrency.ToCurrency == aSymbol, true);
            return success;
        }
    }
}