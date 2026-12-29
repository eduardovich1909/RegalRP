using System;
using System.Linq;
using System.Collections.Generic;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Database;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using NeptuneEvo.VehicleModel;
using NeptuneEvo.Table.Tasks.Models;
using NeptuneEvo.Table.Tasks.Player;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    public sealed class FactionCargo:Script
    {
        private const string Prefix="FactionCargoDraft:";
        private static readonly nLog Log=new nLog("FactionCargo");
        private static readonly object Gate=new object();
        private static readonly Dictionary<int,ExtColShape> Shapes=new Dictionary<int,ExtColShape>();
        private static readonly HashSet<string> PendingPlates=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<int> PendingActors=new HashSet<int>();
        private static readonly CargoIntentStore Menus=new CargoIntentStore(),Drafts=new CargoIntentStore();
        private sealed class Context
        {
            internal CargoSnapshot Quote;
            internal ExtVehicle Vehicle;
            internal VehicleLocalData Local;
            internal FractionVehicleData Fleet;
            internal FractionMemberData Member;
            internal FractionData ActorFaction,Target;
            internal ExtColShape Shape;
        }
        internal static void RegisterShape(int id,ExtColShape shape)
        {if(shape==null)throw new InvalidOperationException("Cargo stock shape missing.");lock(Gate)Shapes.Add(id,shape);}
        internal static bool IsBlocked(string plate)
        {
            if(string.IsNullOrWhiteSpace(plate))return false;
            lock(Gate)if(PendingPlates.Contains(plate.Trim()))return true;
            return InventoryAccess.IsBlocked(FactionCargoStore.Owner(plate));
        }
        internal static bool ActorBlocked(int actor){lock(Gate)return PendingActors.Contains(actor);}
        internal static void FreezeScope(string plate,int actor)
        {
            lock(Gate){if(!string.IsNullOrWhiteSpace(plate))PendingPlates.Add(plate.Trim());if(actor>0)PendingActors.Add(actor);}
            if(!string.IsNullOrWhiteSpace(plate))InventoryAccess.Block(FactionCargoStore.Owner(plate));
        }
        internal static void RestorePending(IEnumerable<FactionCargoReceipt> receipts)
        {
            var pending=receipts.Where(x=>!x.Published).ToArray();
            foreach(var group in pending.GroupBy(x=>x.TargetFraction))
            {
                var state=Fractions.Manager.GetFractionData(group.Key)?.Resources;
                if(state?.Frozen==true)continue;
                using var lease=state?.TryAcquire();
                if(lease==null)throw new InvalidOperationException("Pending cargo stock requires reconciliation.");
                lease.Freeze();
            }
            foreach(var r in pending)FreezeScope(r.Plate,r.Actor);
            if(pending.Length>0)Log.Write($"Pending faction cargo transfers: {pending.Length}.",nLog.Type.Error);
        }
        internal static void Invalidate(ExtPlayer p)
        {
            var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();
            if(a==null||c==null||s==null)return;
            Menus.Cancel(c.UUID,p,a,c,s);Drafts.Cancel(c.UUID,p,a,c,s);
        }
        internal static void InvalidateVehicle(ExtVehicle vehicle)
        {
            var occupants=vehicle?.GetVehicleLocalData()?.Occupants?.ToArray();
            if(occupants!=null)foreach(var p in occupants)Invalidate(p);
        }
        private static void Error(ExtPlayer p)=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,"Перевозка ресурсов не выполнена. Проверьте транспорт, склад и количество, откройте меню заново.",4000);
        private static Context Capture(ExtPlayer p)
        {
            var auth=GovernmentFuel.CaptureFactionAuthority(p,out var member,out var actorFaction);
            if(auth==null||p.Health<=0||!p.IsInVehicle||p.Dimension!=0||ActorBlocked(auth.Uuid))return null;
            var c=p.GetCharacterData();var s=p.GetSessionData();
            if(s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null)return null;
            var vehicle=p.Vehicle as ExtVehicle;var local=vehicle?.GetVehicleLocalData();
            if(vehicle==null||!vehicle.Exists||local==null||local.Access!=VehicleAccess.Fraction||vehicle.Dimension!=0||
                VehicleStreaming.VehiclesDelele.Contains(vehicle)||local.IsDeath||local.IsTicket||local.AttachToPlayer!=null||
                local.MechanicServiceBlocked||local.FuelDepotBlocked||!local.Occupants.Contains(p)||!ReferenceEquals(p.Vehicle,vehicle))return null;
            string plate=local.NumberPlate;
            if(!FactionCargoStore.ValidPlate(plate)||vehicle.NumberPlate!=plate||IsBlocked(plate)||
                !ReferenceEquals(VehicleData.LocalData.Repository.GetVehicleToNumber(VehicleAccess.Fraction,plate),vehicle)||VehicleManager.GetVehicleToNumber(plate)!=null)return null;
            var fleetFaction=Fractions.Manager.GetFractionData(local.Fraction);
            if(fleetFaction==null||!fleetFaction.Vehicles.TryGetValue(plate,out var fleet)||fleet==null||fleet.Dimension!=0||fleet.rank!=local.MinRank||
                vehicle.Model!=NAPI.Util.GetHashKey(fleet.model))return null;
            int targetId=s.OnFracStock;var target=Fractions.Manager.GetFractionData(targetId);
            if(target==null)return null;
            ExtColShape shape;lock(Gate)Shapes.TryGetValue(targetId,out shape);
            if(shape==null||!shape.Exists||!CustomColShape.IsPointWithinColshape(shape,p.Position)||
                p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.FractionStock&&x.Index==targetId&&x.ListId==1)!=true)return null;
            var quote=new CargoSnapshot{Authority=auth,TargetFraction=targetId,FleetFraction=local.Fraction,FleetRank=fleet.rank,Slots=vMain.GetMaxSlots(vehicle.Model),
                Plate=plate,Model=fleet.model,Hour=DateTime.Now.Hour,AdminLevel=c.AdminLVL,CanMats=local.CanMats,CanDrugs=local.CanDrugs,CanMedkits=local.CanMedKits,
                StockOpen=target.IsOpenStock,OnDuty=s.WorkData.OnDuty,IsDriver=p.VehicleSeat==(int)VehicleSeat.Driver,Stock=target.Resources.Current,StockEpoch=target.StockEpoch};
            if(!FactionCargoStore.ValidContext(quote))return null;
            return new Context{Quote=quote,Vehicle=vehicle,Local=local,Fleet=fleet,Member=member,ActorFaction=actorFaction,Target=target,Shape=shape};
        }
        private static bool BindAction(ExtPlayer p,Context context,FractionResourceKind kind,StockMoneyDirection direction)
        {
            if(context==null||context.Target.Resources.Frozen)return false;
            var q=context.Quote;q.Kind=kind;q.Direction=direction;
            if(!FactionCargoStore.Valid(q))return false;
            return direction!=StockMoneyDirection.Take||kind==FractionResourceKind.Medkits||kind==FractionResourceKind.Materials&&q.TargetFraction==FactionCargoStore.Army||p.IsFractionAccess(NeptuneEvo.Table.Models.RankToAccess.TakeStock);
        }
        private static bool Matches(CargoIntent intent,Context x,ExtPlayer p,IReadOnlyList<global::Database.ItemsData> rows)=>x!=null&&intent!=null&&
            intent.Matches(x.Quote,rows,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),x.Member,x.ActorFaction,x.Shape,x.Vehicle,x.Local,x.Fleet,x.Target,DateTime.UtcNow);
        private static bool SameNative(Context a,Context b)=>a!=null&&b!=null&&FactionCargoStore.SameContext(a.Quote,b.Quote)&&ReferenceEquals(a.Vehicle,b.Vehicle)&&ReferenceEquals(a.Local,b.Local)&&
            ReferenceEquals(a.Fleet,b.Fleet)&&ReferenceEquals(a.Member,b.Member)&&ReferenceEquals(a.ActorFaction,b.ActorFaction)&&ReferenceEquals(a.Target,b.Target)&&ReferenceEquals(a.Shape,b.Shape);
        internal static string OpenMenu(ExtPlayer p)
        {
            try
            {
                FactionStockMoney.Invalidate(p);
                lock(Fractions.Manager.MembershipGate)
                {
                    var x=Capture(p);if(x==null)return "";
                    var menu=Menus.Issue(x.Quote,null,true,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),x.Member,x.ActorFaction,x.Shape,x.Vehicle,x.Local,x.Fleet,x.Target,DateTime.UtcNow);
                    return menu?.Token.ToString("N")??"";
                }
            }
            catch(Exception e){Log.Write($"Cargo menu: {e.GetType().Name}");return "";}
        }
        [RemoteEvent("server.fraccargo.cancel")]
        public static void Cancel(ExtPlayer p,string raw)
        {
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a!=null&&c!=null&&s!=null&&Guid.TryParseExact(raw,"N",out var token))Menus.Cancel(c.UUID,p,a,c,s,token);
        }
        [RemoteEvent("server.fraccargo.draft")]
        public static void StartDraft(ExtPlayer p,string raw,int kind,int direction)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||kind<1||kind>3||(direction!=1&&direction!=2)||!Guid.TryParseExact(raw,"N",out var token))return;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    var menu=Menus.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);
                    var x=Capture(p);
                    if(menu==null||!Matches(menu,x,p,null)||!BindAction(p,x,(FractionResourceKind)kind,(StockMoneyDirection)direction)){Error(p);return;}
                    var rows=Chars.Repository.CaptureFactionCargoInventory(x.Quote.Plate,x.Quote.Slots);
                    var draft=Drafts.Issue(x.Quote,rows,false,p,a,c,s,x.Member,x.ActorFaction,x.Shape,x.Vehicle,x.Local,x.Fleet,x.Target,DateTime.UtcNow);
                    if(draft==null){Error(p);return;}
                    Trigger.ClientEvent(p,"openInput",direction==1?"Загрузить ресурсы":"Выгрузить ресурсы","Введите количество",4,Prefix+draft.Token.ToString("N"));
                }
            }
            catch(Exception e){Log.Write($"Cargo draft: {e.GetType().Name}");Error(p);}
        }
        internal static void DraftInput(ExtPlayer p,string callback,string text)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||callback.Length!=Prefix.Length+32||!Guid.TryParseExact(callback.Substring(Prefix.Length),"N",out var token))return;
                var draft=Drafts.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(draft==null)return;
                if(!int.TryParse(text,out int amount)||amount<=0){Error(p);return;}
                var quote=draft.Quote;CargoResult completed=null;FractionData affected=null;
                lock(Chars.Repository.InventoryDragGate)
                lock(Fractions.Manager.MembershipGate)
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);return;}
                    try
                    {
                        lock(a)lock(c)
                        lock(Chars.WarehouseCache.Gate(FactionCargoStore.Owner(quote.Plate)))
                        {
                            var x=Capture(p);
                            if(!BindAction(p,x,quote.Kind,quote.Direction)){Error(p);return;}
                            var rows=Chars.Repository.CaptureFactionCargoInventory(x.Quote.Plate,x.Quote.Slots);
                            if(rows==null||!Matches(draft,x,p,rows)){Error(p);return;}
                            using var lease=x.Target.Resources.TryAcquire();
                            if(lease==null){Error(p);return;}
                            bool ExactActor()=>ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s);
                            bool NativeCurrent()=>ExactActor()&&SameNative(x,Capture(p));
                            bool Current()
                            {
                                if(!ExactActor())return false;
                                var now=Capture(p);
                                return BindAction(p,now,quote.Kind,quote.Direction)&&Matches(draft,now,p,Chars.Repository.CaptureFactionCargoInventory(quote.Plate,quote.Slots));
                            }
                            if(!Current()||Chars.Repository.CommitFactionCargoTransfer(p,x.Quote,token,amount,lease,rows,Current,NativeCurrent,out completed)!=CargoStatus.Applied)
                            {Error(p);return;}
                            affected=x.Target;
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                }
                if(completed==null)return;
                try{Effects(p,affected,completed);}catch(Exception e){Log.Write($"Cargo post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Log.Write($"Cargo transfer: {e.GetType().Name}");Error(p);}
        }
        private static void Effects(ExtPlayer p,FractionData target,CargoResult result)
        {
            var r=result.Receipt;bool take=r.Direction==(int)StockMoneyDirection.Take;string item;DataName message,logName;FractionLogsType type;
            switch((FractionResourceKind)r.Kind)
            {
                case FractionResourceKind.Materials:
                    item="mats";message=take?DataName.YouLoadedMat:DataName.YouLoadedMats;logName=take?DataName.ZagruzilMatsSoSklad:DataName.LoadedMats;type=FractionLogsType.TakeMedkits;
                    if(!take)p.AddTableScore(TableTaskId.Item16);break;
                case FractionResourceKind.Drugs:
                    item="drugs";message=take?DataName.LoadDrugs:DataName.UnloadedDrugs;logName=take?DataName.LloadedDrugs:DataName.LoadedDrugs;type=FractionLogsType.TakeDrugs;
                    if(!take)p.AddTableScore(TableTaskId.Item33);break;
                default:
                    item="medkits";message=take?DataName.LoadAptekas:DataName.UnloadedAptekas;logName=take?DataName.LoadedAptekasFromSklad:DataName.LoadedAptekas;type=FractionLogsType.TakeMedkits;
                    if(!take)p.AddTableScore(TableTaskId.Item22);break;
            }
            GameLog.Stock(p.GetFractionId(),r.Actor,p.Name,item,r.Amount,take?"out":"in");
            Fractions.Table.Logs.Repository.AddLogs(p,type,LangFunc.GetText(LangType.Ru,logName,Fractions.Manager.GetName(r.TargetFraction),r.Amount));
            foreach(var change in result.Plan.Changes.Where(x=>x.Before==null&&x.After!=null))
                GameLog.Items($"newItem({change.After.AutoId})",FactionCargoStore.Owner(r.Plate),change.After.ItemId.Value,change.After.ItemCount.Value,change.After.ItemData);
            target.UpdateLabel();Notify.Send(p,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,message),3000);
        }
    }
}
