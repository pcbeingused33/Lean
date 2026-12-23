/*
 * QUANTCONNECT.COM - Democratizing Finance, Empowering Individuals.
 * Lean Algorithmic Trading Engine v2.0. Copyright 2014 QuantConnect Corporation.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
*/

using System;
using System.Linq;
using NUnit.Framework;
using QuantConnect.Data;
using QuantConnect.Data.Market;
using QuantConnect.Interfaces;
using QuantConnect.Orders;
using QuantConnect.Orders.Fills;
using QuantConnect.Securities.Equity;
using QuantConnect.Tests.Common.Data;

namespace QuantConnect.Tests.Common.Orders.Fills
{
    public partial class EquityFillModelTests
    {
        [Test]
        public void MarketFillUsesTradePriceWhenQuoteBarMissesOrderSide()
        {
            // QuoteBar.Close is the remaining side when the other is null. A market sell must not
            // fill at that ask, and a market buy must not fill at that bid; the present side is still used.
            const decimal askClose = 408.29m;
            const decimal bidClose = 401.10m;
            const decimal tradeClose = 405.355m;

            var configTradeBar = CreateTradeBarConfig(Symbols.SPY);
            var configQuoteBar = new SubscriptionDataConfig(configTradeBar, typeof(QuoteBar));
            var configProvider = new MockSubscriptionDataConfigProvider(configQuoteBar);
            configProvider.SubscriptionDataConfigs.Add(configTradeBar);
            var equity = CreateEquity(configTradeBar);

            var barTime = new DateTime(2014, 6, 24, 12, 0, 0).AddMinutes(-1);
            var orderTime = new DateTime(2014, 6, 24, 12, 0, 0).ConvertToUtc(equity.Exchange.TimeZone);
            equity.SetMarketPrice(new TradeBar(barTime, Symbols.SPY, 403.40m, 407.37m, 403.40m, tradeClose, 1697));

            var model = (EquityFillModel)equity.FillModel;
            var parametersSpan = Time.OneHour;

            equity.SetMarketPrice(new QuoteBar(barTime, Symbols.SPY, null, 0,
                new Bar(420m, 420m, askClose, askClose), 280));

            var askOnlySell = FillAt(model, equity, configProvider, parametersSpan, -100, orderTime);
            Assert.AreEqual(OrderStatus.Filled, askOnlySell.Status);
            Assert.AreEqual(-100, askOnlySell.FillQuantity);
            Assert.AreEqual(tradeClose, askOnlySell.FillPrice);
            Assert.IsTrue(askOnlySell.Message.StartsWith("Warning: No quote information", StringComparison.InvariantCultureIgnoreCase));

            var askOnlyBuy = FillAt(model, equity, configProvider, parametersSpan, 100, orderTime);
            Assert.AreEqual(OrderStatus.Filled, askOnlyBuy.Status);
            Assert.AreEqual(100, askOnlyBuy.FillQuantity);
            Assert.AreEqual(askClose, askOnlyBuy.FillPrice);
            Assert.AreEqual(string.Empty, askOnlyBuy.Message);

            equity.SetMarketPrice(new QuoteBar(barTime, Symbols.SPY,
                new Bar(405m, 405.5m, 404m, bidClose), 100, null, 0));

            var bidOnlySell = FillAt(model, equity, configProvider, parametersSpan, -100, orderTime);
            Assert.AreEqual(OrderStatus.Filled, bidOnlySell.Status);
            Assert.AreEqual(bidClose, bidOnlySell.FillPrice);
            Assert.AreEqual(string.Empty, bidOnlySell.Message);

            var bidOnlyBuy = FillAt(model, equity, configProvider, parametersSpan, 100, orderTime);
            Assert.AreEqual(OrderStatus.Filled, bidOnlyBuy.Status);
            Assert.AreEqual(tradeClose, bidOnlyBuy.FillPrice);
            Assert.IsTrue(bidOnlyBuy.Message.StartsWith("Warning: No quote information", StringComparison.InvariantCultureIgnoreCase));
        }

        private static OrderEvent FillAt(EquityFillModel model, Equity equity,
            ISubscriptionDataConfigProvider configProvider, TimeSpan stalePriceTime, decimal quantity, DateTime orderTime)
        {
            var order = new MarketOrder(equity.Symbol, quantity, orderTime);
            return model.Fill(new FillModelParameters(equity, order, configProvider, stalePriceTime, null)).Single();
        }
    }
}
