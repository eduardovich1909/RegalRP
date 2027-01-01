using System;
using System.Collections.Generic;
using NeptuneEvo.BattlePass.Models;

namespace NeptuneEvo.BattlePass
{
    // Existing virtual-RB purchase paths only. The accepted balance operation
    // must precede entitlement/progress changes. This is not a DB transaction.
    internal static class BattlePassPurchase
    {
        internal static bool TryGetOffer(IReadOnlyList<BattlePassBuyLvl> offers, int index, out BattlePassBuyLvl offer)
        {
            offer = null;
            if (offers == null || index < 0 || index >= offers.Count) return false;
            var selected = offers[index];
            if (selected == null || selected.Lvl <= 0 || selected.PriceRB <= 0) return false;
            offer = selected;
            return true;
        }

        internal static bool TryUnlockPremium(BattlePassData data, Func<bool> acceptPayment)
        {
            if (data == null || acceptPayment == null) return false;
            lock (data)
            {
                if (data.IsPremium || !acceptPayment()) return false;
                data.IsPremium = true;
                return true;
            }
        }

        internal static bool TryBuyLevels(BattlePassData data, BattlePassBuyLvl offer, int maxLevel,
            Func<int, bool> debit, out int granted)
        {
            granted = 0;
            if (data == null || offer == null || debit == null || offer.Lvl <= 0 || offer.PriceRB <= 0 || maxLevel <= 0)
                return false;
            lock (data)
            {
                if (data.Lvl < 0 || data.Lvl >= maxLevel || data.TasksDay == null || data.TasksWeek == null)
                    return false;
                // Preserve existing fixed pack price and cap the number granted.
                int count = Math.Min(offer.Lvl, maxLevel - data.Lvl);
                if (!debit(offer.PriceRB)) return false;
                data.Lvl += count;
                if (data.Lvl == maxLevel)
                {
                    data.Exp = 0;
                    data.TasksDay.Clear();
                    data.TasksWeek.Clear();
                }
                granted = count;
                return true;
            }
        }
    }
}
