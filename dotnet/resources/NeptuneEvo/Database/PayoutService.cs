using System;
using System.Linq;
using System.Threading.Tasks;
using global::Database;
using LinqToDB;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.MoneySystem;
using Redage.SDK;

namespace NeptuneEvo.Database
{
    // Durable pending obligations are processed by the existing money worker.
    // Backpressure and capacity failures leave the original receipt pending.
    public static class PayoutService
    {
        private static readonly nLog Log=new nLog("SystemPayouts");
        private static int offset;
        public static bool Enqueue(string source,int uuid,int amount,bool bank=false,string detail="")
        {
            try{using var db=new ServerBD("MainDB");return PayoutStore.Enqueue(db,source,uuid,amount,bank,detail)!=null;}
            catch(Exception e){Log.Write($"Payout intent failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }
        public static async Task ProcessBatch()
        {
            using var db=new ServerBD("MainDB");
            var list=await db.GetTable<PayoutRow>().Where(r=>!r.Settled).OrderBy(r=>r.Source).Skip(offset).Take(32).ToListAsync();
            offset=list.Count<32?0:offset+32;
            foreach(var row in list)
            {
                try
                {
                    bool paid;
                    if(row.PreferBank)
                    {
                        var recipient=await db.Characters.SingleOrDefaultAsync(c=>c.Uuid==row.Uuid&&!c.IsDelete);
                        var bankId=recipient?.Bank??0;
                        var name=recipient?.Firstname+"_"+recipient?.Lastname;
                        bool validBank=bankId>0&&await db.Money.AnyAsync(b=>b.Id==bankId&&b.Type==1&&b.Holder==name);
                        if(validBank)
                        {
                            paid=Bank.SettlePayout(row,bankId);
                            if(paid)GameLog.Money("system",$"player({row.Uuid})",row.Amount,row.Source);
                            continue;
                        }
                    }
                    var player=Main.GetPlayerByUUID(row.Uuid);
                    paid=player!=null?Models.Money.SettleWalletPayout(player,row):await OfflineBalances.SettlePayout(row);
                    if(paid)GameLog.Money("system",$"player({row.Uuid})",row.Amount,row.Source);
                }
                catch(Exception e){Log.Write($"Payout processing failed: {e.GetType().Name}",nLog.Type.Error);}
            }
        }
    }
}
