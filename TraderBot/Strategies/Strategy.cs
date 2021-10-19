using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Storage;
using Action = Trader.Models.Action;

namespace Trader.Strategies {
    public abstract class Strategy {
        public bool IsPaper { get; set; }

        public virtual Task Start(string aSymbol) {
            throw new NotImplementedException();
        }

        public virtual Task Start(string aSymbol, decimal aTradeAmount) {
            throw new NotImplementedException();
        }

        protected static async Task PopulateCoins(List<Coin> someCoins, List<Exchange> someExchanges) {
            foreach (var exchange in someExchanges) {
                var coins = await exchange.GetCoins();
                someCoins.AddRange(coins);
            }
        }

        protected static Action StoreAction(Guid aWorkflowId, string anActionType, string aStatus, string aStrategy) {
            var action = new Models.Action {
                WorkflowId = aWorkflowId,
                Type = anActionType,
                Status = aStatus,
                Strategy = aStrategy
            };
            SqlHelper.Insert(action);
            return action;
        }
    }
}