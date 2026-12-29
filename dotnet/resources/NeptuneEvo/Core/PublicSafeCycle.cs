using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    // Public SAFE gameplay only: house hijack retains its separate legacy
    // event. The initial virtual loot is fixed once by a durable attempt.
    public sealed class PublicSafeCycle:Script
    {
        private static readonly nLog Log=new nLog("PublicSafeCycle");
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int,byte> FrozenSafes=new System.Collections.Concurrent.ConcurrentDictionary<int,byte>();
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<int,byte> FrozenActors=new System.Collections.Concurrent.ConcurrentDictionary<int,byte>();
        internal static bool IsFrozen(int id)=>FrozenSafes.ContainsKey(id);
        internal static bool IsActorPending(int id)=>FrozenActors.ContainsKey(id);
        internal static void FreezeSafe(int id)
        {
            if(id<=0)return;
            FrozenSafes.TryAdd(id,0);
            try{SafeMain.Safes.FirstOrDefault(x=>x.ID==id)?.Quarantine();}
            catch(Exception e){Log.Write($"Public safe quarantine: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void FreezeActor(int actor,IEnumerable<int> ids)
        {
            if(actor<=0)return;
            FrozenActors.TryAdd(actor,0);Inventory.Drop.Repository.FreezeActor(actor,ids);
        }
        internal static void RecoverStartup()
        {
            using var db=new global::Database.ServerBD("MainDB");
            foreach(var r in db.GetTable<SafeAttemptReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    if(!PublicSafeStore.Reconcile(db,r)||!PublicSafeStore.MarkPublished(db,r))throw new InvalidOperationException("Public safe receipt mismatch.");
                }
                catch(Exception e)
                {
                    FreezeSafe(r.SafeId);
                    FreezeActor(r.Actor,db.ItemsData.Where(x=>x.DataId=="char_"+r.Actor).Select(x=>x.AutoId).ToArray().Concat(new[]{r.SourceSqlId}));
                    Log.Write($"Public safe receipt needs reconciliation: {e.GetType().Name}",nLog.Type.Error);
                }
            }
            // Claims must reconcile the exact bag and remaining revision
            // BEFORE the normal world-round close clears unclaimed contents.
            foreach(var r in db.GetTable<SafeLootReceipt>().Where(x=>!x.Published).ToArray())
            {
                try
                {
                    if(!PublicSafeLootStore.Reconcile(db,r)||!PublicSafeLootStore.MarkPublished(db,r))
                        throw new InvalidOperationException("Public safe loot receipt mismatch.");
                }
                catch(Exception e)
                {
                    FreezeSafe(r.SafeId);
                    FreezeActor(r.Actor,db.ItemsData.Where(x=>x.DataId=="char_"+r.Actor).Select(x=>x.AutoId).ToArray().Concat(new[]{r.BagSqlId,r.MovedSqlId}));
                    Log.Write($"Public safe loot receipt needs reconciliation: {e.GetType().Name}",nLog.Type.Error);
                }
            }
            // Existing process restart policy discards unclaimed world loot;
            // a restart never reopens a safe or issues another item.
            foreach(var r in db.GetTable<SafeAttemptReceipt>().Where(x=>x.Opened&&x.Published&&!x.Closed).ToArray())
            {
                if(IsFrozen(r.SafeId))continue;
                try{if(!PublicSafeStore.CloseRound(db,r,DateTime.UtcNow,true))throw new InvalidOperationException("Public safe cleanup changed.");}
                catch(Exception e){FreezeSafe(r.SafeId);Log.Write($"Public safe restart cleanup: {e.GetType().Name}",nLog.Type.Error);}
            }
        }
        internal static bool Near(ExtPlayer p,Safe safe)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();var shape=safe?.Shape;
            return a!=null&&c!=null&&s!=null&&p.Exists&&s.IsConnect&&s.BalanceWritesOpen&&c.IsSpawned&&c.IsAlive&&p.Health>0&&
                c.DemorganTime<=0&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed&&!s.CreatorData.Inside&&!Admin.IsServerStoping&&
                !s.IsHicjacking&&!c.PurchaseProgressUncertain&&!a.PurchaseStateUncertain&&!IsActorPending(c.UUID)&&
                !InventoryAccess.IsBlocked("char_"+c.UUID)&&a.Chars.Contains(c.UUID)&&ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)&&
                !Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())&&s.ItemsTrade==null&&
                safe!=null&&!IsFrozen(safe.ID)&&SafeMain.Safes.Count(v=>v.ID==safe.ID)==1&&SafeMain.Safes.Contains(safe)&&
                s.TempSafeID==safe.ID&&p.Dimension==0&&UpdateData.GetPlayerDimension(p)==0&&shape!=null&&shape.Exists&&
                CustomColShape.IsPointWithinColshape(shape,p.Position)&&p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.HouseSafe&&x.Index==safe.ID)==true;
        }
        private static bool Partner(ExtPlayer p)=>Main.GetPlayersInRadiusOfPosition(p.Position,7).Any(other=>other!=p&&other!=null&&other.Exists&&
            other.GetSessionData()?.IsConnect==true&&other.GetCharacterData()!=null&&UpdateData.GetPlayerDimension(other)==0&&other.Position.DistanceTo(p.Position)<=7&&
            other.GetFractionMemberData()!=null&&PublicSafeStore.GangOrBiker(other.GetFractionMemberData().Id));
        private static SafeAttemptSnapshot Capture(ExtPlayer p,Safe safe,out FractionMemberData member,out FractionData faction)
        {
            member=null;faction=null;
            if(!Near(p,safe)||safe.IsOpen||!p.HasSharedData("IS_MASK")||!p.GetSharedData<bool>("IS_MASK")||!Partner(p))return null;
            var auth=GovernmentFuel.CaptureFactionAuthority(p,out member,out faction);
            if(auth==null||!PublicSafeStore.GangOrBiker(auth.FractionId))return null;
            var q=new SafeAttemptSnapshot{Config=safe.Config,Authority=auth,Mask=true,Partner=true,Source=Chars.Repository.CapturePublicSafeSource(p)};
            return PublicSafeStore.Valid(q)?q:null;
        }
        internal static void ReleaseExpired(Safe safe)
        {
            var attempt=safe?.Attempt;var occupant=safe?.Occupier;
            if(attempt!=null&&(attempt.Expires<=DateTime.UtcNow||occupant?.GetSessionData()?.IsConnect!=true))
                Cancel(occupant,safe,true);
            else if(attempt==null&&safe!=null&&safe.Occupier!=null)safe.Occupier=null;
        }
        internal static bool Begin(ExtPlayer p,Safe safe)
        {
            try
            {
                lock(Chars.Repository.InventoryDragGate)lock(Fractions.Manager.MembershipGate)
                {
                    ReleaseExpired(safe);
                    if(safe==null||safe.Occupier!=null||safe.Attempt!=null||safe.IsOpen||
                        DateTime.Now<SafeMain.NextRobbery&&SafeMain.NowRobberyID!=safe.ID)return false;
                    var q=Capture(p,safe,out var member,out var faction);
                    if(q==null)return false;
                    var attempt=SafeDialAttempt.Issue(q,safe.LockAngles.ToArray(),p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),member,faction,safe,safe.Shape,DateTime.UtcNow);
                    if(attempt==null)return false;
                    safe.Attempt=attempt;safe.Occupier=p;p.GetSessionData().CurrentStage=0;
                    Trigger.ClientEvent(p,"dial","open",attempt.Angle,false,attempt.Token.ToString("N"));
                    return true;
                }
            }
            catch(Exception e){Cancel(p,safe,true);Log.Write($"Public safe begin: {e.GetType().Name}");return false;}
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Операция с игровым сейфом не выполнена. Проверьте условия и попробуйте снова.",3000);
        private static void Release(ExtPlayer p,Safe safe,SafeDialAttempt attempt,bool closeUi)
        {
            if(safe==null||!ReferenceEquals(safe.Attempt,attempt))return;
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            bool exact=attempt!=null&&attempt.Actor(p,a,c,s)&&ReferenceEquals(safe.Occupier,p);
            attempt?.Cancel();safe.Attempt=null;safe.Occupier=null;
            if(!exact||s==null||s.IsHicjacking)return;
            s.CurrentStage=-1;
            if(closeUi&&s.IsConnect)Trigger.ClientEvent(p,"dial","close");
        }
        internal static void Cancel(ExtPlayer p,Safe safe,bool closeUi=false)
        {
            if(safe==null||!ReferenceEquals(safe.Occupier,p))return;
            Release(p,safe,safe.Attempt,closeUi);
        }
        internal static void CancelActor(ExtPlayer p)
        {
            foreach(var safe in SafeMain.Safes.Where(x=>ReferenceEquals(x.Occupier,p)).ToArray())Cancel(p,safe,true);
        }
        // Called before the disconnect routine closes its exact captured
        // session, preserving the old active-attempt lockpick penalty.
        internal static void CancelOnDisconnect(ExtPlayer p)
        {
            foreach(var safe in SafeMain.Safes.Where(x=>ReferenceEquals(x.Occupier,p)).ToArray())
            {
                var attempt=safe.Attempt;var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(attempt==null||a==null||c==null||s==null||!attempt.Actor(p,a,c,s)||!attempt.Cancel()){Cancel(p,safe);continue;}
                try
                {
                    lock(Chars.Repository.InventoryDragGate)lock(Fractions.Manager.MembershipGate)
                    {
                        if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID))continue;
                        try
                        {
                            lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                            {
                                var q=attempt.Quote;
                                bool Exact()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                                    s.IsConnect&&s.BalanceWritesOpen&&ReferenceEquals(safe.Attempt,attempt)&&ReferenceEquals(safe.Occupier,p)&&!safe.IsOpen;
                                if(Exact())Chars.Repository.CommitPublicSafeAttempt(p,q,attempt.Operation,false,0,Exact,r=>Exact(),out _);
                            }
                        }
                        finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                    }
                }
                catch(Exception e){Log.Write($"Public safe disconnect penalty: {e.GetType().Name}");}
                finally{Release(p,safe,attempt,false);}
            }
        }
        [RemoteEvent("server.safe.dial")]
        public static void Submit(ExtPlayer p,string raw,int angle)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
            var safe=SafeMain.Safes.FirstOrDefault(x=>x.ID==s.TempSafeID);var attempt=safe?.Attempt;
            if(safe==null||attempt==null||!ReferenceEquals(safe.Occupier,p)||!attempt.Actor(p,a,c,s)||attempt.Token!=token)return;
            try
            {
                lock(Chars.Repository.InventoryDragGate)lock(Fractions.Manager.MembershipGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Release(p,safe,attempt,true);return;}
                    try
                    {
                        lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                        {
                            var q=Capture(p,safe,out var member,out var faction);
                            if(!ReferenceEquals(safe.Attempt,attempt)||!ReferenceEquals(safe.Occupier,p)||s.CurrentStage!=attempt.Stage||
                                !attempt.Matches(q,p,a,c,s,member,faction,safe,safe.Shape,DateTime.UtcNow))
                            {Release(p,safe,attempt,true);Error(p);return;}
                            var step=attempt.Step(token,angle,DateTime.UtcNow);
                            if(step==SafeDialResult.Invalid)return;
                            if(step==SafeDialResult.Next)
                            {
                                s.CurrentStage=attempt.Stage;
                                Trigger.ClientEvent(p,"dial","open",attempt.Angle,true,attempt.Token.ToString("N"));
                                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы подобрали {attempt.Stage} из 3 паролей",2000);
                                p.Eval($"mp.game.audio.playSoundFrontend(-1, \"Player_Enter_Line\", \"GTAO_FM_Cross_The_Line_Soundset\", true);");
                                return;
                            }
                            // Terminal stage is consumed before any database/native operation.
                            s.CurrentStage=-1;bool opened=step==SafeDialResult.Completed;
                            var quote=attempt.Quote;
                            if(!PublicSafeStore.TryRange(quote.Config,out int min,out int max)){Release(p,safe,attempt,true);return;}
                            int loot=opened?(min==max?min:SafeMain.SafeRNG.Next(min,max)):0;
                            bool Current()
                            {
                                if(!ReferenceEquals(safe.Attempt,attempt)||!ReferenceEquals(safe.Occupier,p))return false;
                                var current=Capture(p,safe,out var mm,out var ff);
                                return attempt.Finished&&attempt.Bound(current,p,a,c,s,mm,ff,safe,safe.Shape,DateTime.UtcNow);
                            }
                            bool NativeCurrent()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                                ReferenceEquals(safe.Attempt,attempt)&&ReferenceEquals(safe.Occupier,p)&&Near(p,safe);
                            bool applied=Chars.Repository.CommitPublicSafeAttempt(p,quote,attempt.Operation,opened,loot,Current,
                                r=>NativeCurrent()&&(!opened||safe.PublishOpen(r))&&NativeCurrent(),out var receipt);
                            if(applied&&opened&&!safe.ConfirmOpen(receipt))
                            {
                                FreezeSafe(safe.ID);FreezeActor(c.UUID,new[]{quote.Source.AutoId});s.BalanceWritesOpen=false;applied=false;
                            }
                            Release(p,safe,attempt,true);
                            if(!applied||receipt==null){Error(p);return;}
                            GameLog.Items($"usedItem({receipt.SourceSqlId})","publicSafe",PublicSafeStore.Lockpick,1,receipt.SourceData);
                            Notify.Send(p,opened?NotifyType.Success:NotifyType.Error,NotifyPosition.BottomCenter,opened?"Вы успешно взломали сейф":"Неправильный пароль",2000);
                            if(opened)p.Eval($"mp.game.audio.playSoundFrontend(-1, \"Drill_Pin_Break\", \"DLC_HEIST_FLEECA_SOUNDSET\", true);");
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
            }
            catch(Exception e){Release(p,safe,attempt,true);Log.Write($"Public safe attempt: {e.GetType().Name}",nLog.Type.Error);Error(p);}
        }
        private static PublicSafeLootSnapshot CaptureLoot(ExtPlayer p,Safe safe)
        {
            if(!Near(p,safe))return null;
            var round=safe.CaptureLootRound();if(round==null||safe.OpenConfig==null)return null;
            var c=p.GetCharacterData();
            var q=new PublicSafeLootSnapshot{Config=safe.OpenConfig.Copy(),Round=round,Actor=c.UUID,Login=p.GetAccountData().Login,Name=p.Name,
                Equipped=Chars.Repository.CapturePublicSafeEquipped(p)};
            return PublicSafeLootStore.Valid(q)?q:null;
        }
        internal static void Claim(ExtPlayer p,Safe safe)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a==null||c==null||s==null||safe==null)return;
            SafeLootReceipt receipt=null;
            try
            {
                lock(Chars.Repository.InventoryDragGate)
                {
                    if(!Near(p,safe)||!safe.IsOpen||!safe.RoundPublished)return;
                    if(safe.SafeLoot<=0)
                    {Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.SafeNoMoney),3000);return;}
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)lock(Chars.WarehouseCache.Gate("char_"+c.UUID))
                        {
                            var shape=safe.Shape;
                            bool NativeCurrent()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&
                                ReferenceEquals(safe.Shape,shape)&&Near(p,safe)&&safe.IsOpen&&safe.RoundPublished;
                            var q=CaptureLoot(p,safe);
                            if(q==null){Error(p);return;}
                            bool Current()=>NativeCurrent()&&PublicSafeLootStore.Same(q,CaptureLoot(p,safe));
                            var scope=Chars.Repository.CaptureVirtualBagScope(p);
                            if(!Current()||!PublicSafeLootStore.TryPlan(q,scope,out _))
                            {
                                var equipped=q.Equipped;
                                var message=equipped?.ItemId==PublicSafeLootStore.DrillBag?DataName.YouHaveSumka:
                                    equipped?.ItemId==VirtualBagStore.MoneyBagItem?DataName.SumkaFullMoney:DataName.EstSumkaIliDrill;
                                Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,message),3000);return;
                            }
                            if(!Chars.Repository.CommitPublicSafeLoot(p,q,Guid.NewGuid(),scope,Current,NativeCurrent,safe.ApplyLootReceipt,out receipt))
                            {Error(p);return;}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(receipt==null)return;
                GameLog.Items($"publicSafe({receipt.SafeId})",$"char_{receipt.Actor}",VirtualBagStore.MoneyBagItem,1,receipt.BagAfter.ToString());
                if(!ReferenceEquals(p.GetAccountData(),a)||!ReferenceEquals(p.GetCharacterData(),c)||!ReferenceEquals(p.GetSessionData(),s))return;
                Chars.Repository.FinishVirtualBagRedemption(p);
                Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,
                    receipt.BagBefore>0?DataName.InSumkeLefts:DataName.YouGetSumka,receipt.BagBefore>0?receipt.BagAfter:receipt.Amount),3000);
            }
            catch(Exception e){Log.Write($"Public safe loot: {e.GetType().Name}",nLog.Type.Error);Error(p);}
        }
        internal static void Close(Safe safe)
        {
            lock(Chars.Repository.InventoryDragGate)
            {
                if(safe==null||IsFrozen(safe.ID)||!safe.IsOpen||safe.OpenRound==null||DateTime.UtcNow<safe.OpenRound.OpenUntil)return;
                try
                {
                    using var db=new global::Database.ServerBD("MainDB");
                    if(!PublicSafeStore.CloseRound(db,safe.OpenRound,DateTime.UtcNow)||!safe.CloseNative())
                        throw new InvalidOperationException("Public safe close changed.");
                }
                catch(Exception e){FreezeSafe(safe.ID);Log.Write($"Public safe close: {e.GetType().Name}",nLog.Type.Error);}
            }
        }
    }
}
