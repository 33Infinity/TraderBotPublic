using BusinessObjects;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Strategies; //***REMOVED***
using Trader.Utils;

namespace Trader {
    public class Bot {
        private const string ADMINUSERNAME = "ADMIN";
        private static void Main(string[] args) {

            //Console.ReadLine();
            //ProcessTriangleStrategy("BTC");
            //TODO: Get following from db
            //ProcessBottomReversalStrategy("USD");
            
            //ProcessArbitrageStrategy();

            ProcessScalpingStrategy("USD");
            //ProcessBandwagonStrategy("USD");

            //while (!Console.KeyAvailable)
                //Environment.Exit(0);
        }


        private static async void ProcessArbitrageStrategy() {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, "USD");
            var bexchange = exchanges[0];
            var data = await bexchange.GetCandleStickData("BTCUSD", null, 1, 0);
            Console.Write(data);
        }

        //private static async void ProcessAverageStrategy() {
        //    var averageParticipatingExchanges = new List<Exchange> { Exchanges.Bitmart.AuthenticateNew(ADMINUSERNAME) };
        //    var averageStrategy = Average.New(averageParticipatingExchanges);
        //    await averageStrategy.Start("");
        //}

        //private static async void ProcessTriangleStrategy(string aSymbol) {
        //    var triangleStrategy = new Triangle();
        //    await triangleStrategy.Start(aSymbol);
        //}

        private static async void ProcessBottomReversalStrategy(string aSymbol) {
            var bottomReversalStrategy = new BottomReversal();
            await bottomReversalStrategy.Start(ADMINUSERNAME, aSymbol);
        }

        private static async void ProcessMovingAverageStrategy(string aSymbol) {
            var movingAverageStrategy = new MovingAverage();
            await movingAverageStrategy.Start(ADMINUSERNAME, aSymbol);
        }

        private static async void ProcessScalpingStrategy(string aSymbol) {
            var strategy = new Scalping();
            await strategy.Start(ADMINUSERNAME, aSymbol);

            //var forexStrategy = new ForexScalping();
            //await forexStrategy.Start(ADMINUSERNAME, aSymbol);

            //var candlestickDao = new DataAccessObjects.CandlestickDAO();
            //var candles = candlestickDao.GetAllOrderedByInsert("ASC");
            //var simulator = new MomentumEmaCrossSimulator(candles);
            //simulator.Run();

            //HistoricalSimulator.Run();
        }

        private static async void ProcessBandwagonStrategy(string aSymbol) {
            var bandwagonStrategy = new Bandwagon();
            await bandwagonStrategy.Start(ADMINUSERNAME, aSymbol);
        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.CharlesSchwab.AuthenticateNew(ADMINUSERNAME));
    }
}