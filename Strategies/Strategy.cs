using System;
using System.Collections.Generic;
using Trader.Exchanges;
using Trader.Models;
using Trader.Storage;
using Action = Trader.Models.Action;

namespace Trader.Strategies {
    public abstract class Strategy {
        public bool IsPaper { get; set; }

        public abstract void Start(bool isPaper);

        protected static void PopulateCoins(List<Coin> someCoins, List<Exchange> someExchanges) {
            foreach (var exchange in someExchanges) someCoins.AddRange(exchange.GetCoins());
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