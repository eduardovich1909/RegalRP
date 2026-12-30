using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.Core;
using NeptuneEvo.Houses;
using NeptuneEvo.MoneySystem;
using Redage.SDK;

namespace NeptuneEvo.Chars
{
    // A read-only profile projection. An orphaned property/bank must not
    // prevent the player's identity, wallet, licenses or HUD from loading.
    internal static class ProfilePropertyProjection
    {
        private static readonly nLog Log=new nLog("ProfilePropertyProjection");

        private static long? Balance(int bankId,int kind)
        {
            lock(Bank.BalanceLock)
                return Bank.CanResetAuctionBank(bankId,kind)&&Bank.Accounts.TryGetValue(bankId,out var bank)&&bank.Balance>=0
                    ?bank.Balance:(long?)null;
        }

        private static string Dollars(long amount)=>"$"+Wallet.Format(amount);
        private static string Reserve(long? balance,int? limit)=>balance.HasValue
            ?Dollars(balance.Value)+" / "+(limit.HasValue?Dollars(limit.Value):"—"):null;

        internal static void Append(List<object> target,string characterName,IEnumerable<int> businessIds,int vip)
        {
            // Fixed wire positions 29..34, 35..38, including absent entries.
            var home=new object[6];
            try
            {
                var house=HouseManager.GetHouse(characterName,false);
                if(house!=null)
                {
                    home[0]=house.ID;
                    string kind=house.Type>=0&&house.Type<HouseManager.HouseTypeList.Count?HouseManager.HouseTypeList[house.Type]?.Name:null;
                    home[1]=house.Owner==characterName?kind:(string.IsNullOrEmpty(kind)?"Подселение":kind+" · Подселение");
                    var reserve=Balance(house.BankID,2);
                    var values=ProfilePropertyRules.Tax(house.Price,HouseManager.HouseTax,0.026,vip,Main.ServerSettings.IsHouseTax,reserve);
                    home[2]=Reserve(reserve,values.Limit);
                    home[3]=values.Hourly.HasValue?Dollars(values.Hourly.Value):null;
                    home[4]=values.PaidHours;
                    home[5]=house.GarageID==0?0:GarageManager.Garages.TryGetValue(house.GarageID,out var garage)&&garage!=null&&
                        GarageManager.GarageTypes.TryGetValue(garage.Type,out var type)?type.MaxCars:(int?)null;
                }
            }
            catch(Exception e){Log.Write("House projection unavailable: "+e.GetType().Name);}
            target.AddRange(home);

            var business=new object[4];
            try
            {
                // Character's old list can contain a deleted or transferred
                // business. Select only a current owned entry, preserving order.
                var biz=(businessIds??Enumerable.Empty<int>()).Distinct()
                    .Select(id=>BusinessManager.BizList.TryGetValue(id,out var b)?b:null)
                    .FirstOrDefault(b=>b!=null&&!b.IsDeleted&&b.Owner==characterName);
                if(biz!=null)
                {
                    business[0]=biz.ID;
                    var reserve=Balance(biz.BankID,3);
                    var values=ProfilePropertyRules.Tax(biz.SellPrice,biz.Tax,biz.Tax,vip,Main.ServerSettings.IsBusinessTax,reserve);
                    business[1]=Reserve(reserve,values.Limit);
                    business[2]=values.Hourly.HasValue?Dollars(values.Hourly.Value):null;
                    business[3]=values.PaidHours;
                }
            }
            catch(Exception e){Log.Write("Business projection unavailable: "+e.GetType().Name);}
            target.AddRange(business);
        }
    }
}
