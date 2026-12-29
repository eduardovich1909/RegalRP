using System;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Database;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using Localization;

namespace NeptuneEvo.Core
{
    public sealed class OrganizationCreation:Script
    {
        private static readonly nLog Log=new nLog("OrganizationCreation");
        private static readonly OrganizationCreationIntentStore Offers=new OrganizationCreationIntentStore();
        private static readonly object Gate=new object();
        private static readonly HashSet<int> PendingActors=new HashSet<int>(),PendingOrganizations=new HashSet<int>();
        private static ExtPed Registrar;
        private static ExtColShape RegistrarShape;
        internal static bool IsActorPending(int actor){lock(Gate)return PendingActors.Contains(actor);}
        internal static bool IsOrgPending(int org){lock(Gate)return PendingOrganizations.Contains(org);}
        internal static void RememberActor(int actor){lock(Gate)PendingActors.Add(actor);}
        internal static void RegisterNpc(ExtPed ped)
        {
            if(ped==null||!PedSystem.Repository.PedsData.TryGetValue(ped,out var data)||data.ColShape==null)throw new InvalidOperationException("Family registrar missing.");
            lock(Gate){Registrar=ped;RegistrarShape=data.ColShape;}
        }
        private static bool ExactNpc(ExtPlayer p,out ExtPed ped,out ExtColShape shape)
        {
            lock(Gate){ped=Registrar;shape=RegistrarShape;}
            var npc=ped;return p!=null&&p.Exists&&p.Dimension==0&&ped!=null&&ped.Exists&&ped.Dimension==0&&shape!=null&&shape.Exists&&shape.Dimension==0&&
                PedSystem.Repository.PedsData.TryGetValue(ped,out var data)&&ReferenceEquals(data.ColShape,shape)&&CustomColShape.IsPointWithinColshape(shape,p.Position)&&
                p.GetColShapesData()?.Any(x=>x.ColShapeId==ColShapeEnums.OrgCreate&&x.Index==npc.Value)==true;
        }
        private static OrganizationCreationQuote Capture(ExtPlayer p,out ExtPed ped,out ExtColShape shape)
        {
            ped=null;shape=null;
            if(p==null||!p.Exists||p.Health<=0||p.IsInVehicle||Admin.IsServerStoping||!ExactNpc(p,out ped,out shape))return null;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            if(a==null||c==null||s==null||!s.IsConnect||!s.BalanceWritesOpen||!c.IsSpawned||!c.IsAlive||s.DeathData.IsDying||s.DeathData.InDeath||s.CuffedData.Cuffed||
                s.CreatorData.Inside||c.DemorganTime>0||s.Dimension!=0||c.InsideOrganizationID!=-1||s.Following!=null||s.Follower!=null||!a.Chars.Contains(c.UUID)||
                a.PurchaseStateUncertain||c.PurchaseProgressUncertain||!ReferenceEquals(Main.GetPlayerByUUID(c.UUID),p)||!Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)||uuid!=c.UUID||s.Name!=p.Name||
                Players.Disconnect.Repository.SavingAccounts.IsActive(a.Login.ToLowerInvariant())||s.ItemsTrade!=null||s.TradePropertyData!=null||s.SellItemData?.Seller!=null||s.SellItemData?.Buyer!=null||
                IsActorPending(c.UUID)||OrganizationDissolution.IsActorPending(c.UUID)||StateHousePurchase.IsActorPending(c.UUID)||OrganizationCash.IsActorPending(c.UUID)||StationFuel.BuyerPending(c.UUID)||VehicleRecovery.IsPending(c.UUID,0)||
                VehicleSale.HasPending(c.UUID)||BusinessSale.Intents.HasPending(c.UUID,DateTime.UtcNow)||c.Money<0||c.Money>int.MaxValue||p.GetOrganizationMemberData()!=null||
                Organizations.Manager.GetOrganizationMemberData(c.UUID)!=null||Organizations.Manager.HasActiveOwner(c.UUID))return null;
            var q=new OrganizationCreationQuote{Actor=c.UUID,Login=a.Login,Name=p.Name,Price=Main.PricesSettings.CreateOrgPrice,AdminLevel=c.AdminLVL,Warns=c.Warns,DimensionBase=Organizations.Manager.DefaultDimension};
            return OrganizationCreationStore.Valid(q)?q:null;
        }
        private static void Error(ExtPlayer p,string message="Создание семьи не выполнено. Откройте меню у регистратора заново.")=>Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,message,4500);
        private static bool AdmissionNotice(ExtPlayer p)
        {
            var c=p.GetCharacterData();var s=p.GetSessionData();if(c==null||s==null)return false;
            if(c.AdminLVL==1){Error(p,"Недоступно для администрации.");return false;}
            if(c.Warns>=1){Error(p,"Для создания семьи Вы не должны иметь предупреждений (Warns).");return false;}
            if(DateTime.Now<s.TimingsData.NextGlobalChat){Error(p,LangFunc.GetText(LangType.Ru,DataName.Block10Min));return false;}
            return true;
        }
        internal static void Invalidate(ExtPlayer p)
        {var a=p?.GetAccountData();var c=p?.GetCharacterData();var s=p?.GetSessionData();if(a!=null&&c!=null&&s!=null)Offers.Cancel(c.UUID,p,a,c,s);}
        internal static void Open(ExtPlayer p)
        {
            try
            {
                Invalidate(p);if(!ExactNpc(p,out _,out _))return;
                if(!AdmissionNotice(p))return;
                var q=Capture(p,out var ped,out var shape);if(q==null){Error(p);return;}
                var offer=Offers.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),ped,shape,DateTime.UtcNow);
                if(offer!=null)Trigger.ClientEvent(p,"client.org.create.init",q.Price,offer.Token.ToString("N"));
            }
            catch(Exception e){Log.Write($"Family registrar: {e.GetType().Name}");Error(p);}
        }
        private static void Retry(ExtPlayer p,OrganizationCreationQuote previous)
        {
            var q=Capture(p,out var ped,out var shape);
            if(q==null||!OrganizationCreationStore.Same(q,previous)){Trigger.ClientEvent(p,"client.org.create.close");return;}
            var offer=Offers.Issue(q,p,p.GetAccountData(),p.GetCharacterData(),p.GetSessionData(),ped,shape,DateTime.UtcNow);
            if(offer==null)Trigger.ClientEvent(p,"client.org.create.close");else Trigger.ClientEvent(p,"client.org.create.retry",offer.Token.ToString("N"));
        }
        [RemoteEvent("server.org.create.cancel")]
        public static void Cancel(ExtPlayer p,string raw)
        {var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();if(a!=null&&c!=null&&s!=null&&Guid.TryParseExact(raw,"N",out var token))Offers.Cancel(c.UUID,p,a,c,s,token);}
        [RemoteEvent("server.org.create.confirm")]
        public static void Confirm(ExtPlayer p,string raw,bool crime,string name)=>Trigger.SetMainTask(()=>ConfirmMain(p,raw,crime,name));
        private static void ConfirmMain(ExtPlayer p,string raw,bool crime,string name)
        {
            try
            {
                var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
                if(a==null||c==null||s==null||!Guid.TryParseExact(raw,"N",out var token))return;
                var offer=Offers.Take(c.UUID,token,p,a,c,s,DateTime.UtcNow);if(offer==null)return;
                if(!AdmissionNotice(p)){Trigger.ClientEvent(p,"client.org.create.close");return;}
                var q=Capture(p,out var ped,out var shape);
                if(q==null||!offer.Matches(q,p,a,c,s,ped,shape,DateTime.UtcNow)){Error(p);Trigger.ClientEvent(p,"client.org.create.close");return;}
                if(name==null||name.Length<3||name.Length>30){Error(p,"Название семьи должно содержать от 3 до 30 допустимых символов.");Retry(p,q);return;}
                string clean=Main.BlockSymbols(Main.RainbowExploit(name));
                string testmsg=clean.ToLowerInvariant();string reserved=testmsg.Trim();
                if(Main.ServerNumber!=0&&(reserved.Equals("admins")||reserved.Equals("admin")||reserved.Equals("administrator")||reserved.Equals("administrators")))
                {Error(p);Retry(p,q);return;}
                if(Main.stringGlobalBlock.Any(x=>testmsg.Contains(x)))
                {
                    s.TimingsData.NextGlobalChat=DateTime.Now.AddMinutes(10);
                    Trigger.SendToAdmins(3,"!{#636363}[A] "+LangFunc.GetText(LangType.Ru,DataName.AdminAlertFTableNews,p.Name,p.Value,clean));
                    Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.RestrictedWordsTableNews),15000);
                    Trigger.ClientEvent(p,"client.org.create.close");return;
                }
                // Match the actual single-line creation form after applying the legacy word filter.
                if(!OrganizationCreationStore.ValidName(clean)){Error(p,"Название семьи должно содержать от 3 до 30 допустимых символов.");Retry(p,q);return;}
                if(Organizations.Manager.HasActiveName(clean)){Error(p,$"К сожалению, семья с названием {clean} уже существует.");Retry(p,q);return;}
                if(!OrganizationCreationStore.TryPrice(q.Price,(int)c.Money,out _)){Error(p,"У Вас не хватает денег для создания семьи.");Trigger.ClientEvent(p,"client.org.create.close");return;}
                OrganizationCreationReceipt receipt=null;
                if(!Character.Load.Events.CharacterRequests.TryEnter(c.UUID)){Error(p);Retry(p,q);return;}
                try
                {
                    lock(a)lock(c)
                    {
                        if(!System.Threading.Monitor.TryEnter(Organizations.Manager.MembershipGate)){Error(p);Retry(p,q);return;}
                        try
                        {
                        bool Current()
                        {
                            var current=Capture(p,out var n,out var x);
                            return current!=null&&ReferenceEquals(p.GetAccountData(),a)&&ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&offer.Matches(current,p,a,c,s,n,x,DateTime.UtcNow)&&
                                !Organizations.Manager.HasActiveName(clean)&&DateTime.Now>=s.TimingsData.NextGlobalChat;
                        }
                        if(!Current()||!OrganizationCreationStore.TryPrice(q.Price,(int)c.Money,out _)){Error(p);Retry(p,q);return;}
                        var scope=new OrganizationCreationSnapshot{Quote=q,OrganizationName=clean,Crime=crime,Cash=(int)c.Money,Ranks=JsonConvert.SerializeObject(Organizations.Manager.OrganizationDefaultRanks)};
                        if(!NeptuneEvo.Database.Models.Money.CommitOrganizationCreation(p,scope,token,Current,r=>Organizations.Manager.PublishCommittedCreation(p,r),r=>Quarantine(r,p),out receipt))
                        {
                            Error(p);if(ReferenceEquals(p.GetCharacterData(),c)&&ReferenceEquals(p.GetSessionData(),s)&&!IsActorPending(c.UUID))Retry(p,q);else Trigger.ClientEvent(p,"client.org.create.close");return;
                        }
                        }
                        finally{System.Threading.Monitor.Exit(Organizations.Manager.MembershipGate);}
                    }
                }
                finally{Character.Load.Events.CharacterRequests.Exit(c.UUID);}
                if(receipt==null)return;
                try
                {
                    Trigger.ClientEvent(p,"client.org.create.close");Trigger.ClientEvent(p,"client.charStore.Money",receipt.CashAfter);
                    NAPI.Chat.SendChatMessageToAll("!{#50C878}"+$"В штате была зарегистрирована новая семья - {receipt.OrganizationName}!");
                    EventSys.SendCoolMsg(p,"Семья","Создание семьи",$"Поздравляем Вас с регистрацией собственной семьи - {receipt.OrganizationName}!","",10000);
                    GameLog.Money($"player({receipt.Actor})","server",receipt.Price,$"CreateOrg({receipt.OrgId})");
                }
                catch(Exception e){Log.Write($"Family creation post-commit effect: {e.GetType().Name}");}
            }
            catch(Exception e){Log.Write($"Family creation confirmation: {e.GetType().Name}");Error(p);}
        }
        private static void Quarantine(OrganizationCreationReceipt r,ExtPlayer p=null)
        {
            if(r==null)return;
            lock(Gate){PendingActors.Add(r.Actor);PendingOrganizations.Add(r.OrgId);}
            var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);
            if(org!=null)
            {
                using(var cash=org.Treasury.TryAcquire())cash?.Freeze();
                using(var resources=org.Resources.TryAcquire())resources?.Freeze();
            }
            if(p!=null&&p.GetCharacterData()?.UUID==r.Actor&&p.GetCharacterData().InsideOrganizationID==r.OrgId)Organizations.Manager.RemovePlayer(p);
            Log.Write($"Pending family creation {r.OrgId} requires reconciliation.",nLog.Type.Error);
        }
        internal static void RestorePending(ServerBD db)
        {
            foreach(var r in db.GetTable<OrganizationCreationReceipt>().Where(x=>!x.Published).ToArray())
            {
                var org=Organizations.Manager.GetOrganizationDataForRecovery(r.OrgId);var member=Organizations.Manager.GetOrganizationMemberData(r.Actor,r.OrgId);
                if(org!=null&&member!=null&&org.OwnerUUID==r.Actor&&org.Name==r.OrganizationName&&org.Status&&org.CrimeOptions==r.Crime&&org.OfficeUpgrade==0&&!org.Stock&&!org.IsOpenStock&&
                    org.Treasury.Balance==0&&org.Resources.Current==new FractionResourceSnapshot(0,0,0)&&!org.Treasury.Frozen&&!org.Resources.Frozen&&org.Date==r.Founded&&
                    Organizations.Manager.DefaultDimension==r.DimensionBase&&OrgVehicleGovSaleStore.JsonEqual(JsonConvert.SerializeObject(org.Ranks),r.Ranks)&&org.GarageExitShape!=null&&org.GarageExitShape.Exists&&org.GarageExitShape.Dimension==org.GetDimension()&&org.GarageExitShape.ColShapeData?.Index==4&&
                    org.StockLabel!=null&&org.StockLabel.Exists&&org.StockLabel.Dimension==org.GetDimension()&&member.UUID==r.Actor&&member.Name==r.Name&&member.Id==r.OrgId&&member.Rank==2&&member.Date==r.Founded&&member.LastLoginDate==r.Founded&&member.DepartmentId==0&&member.DepartmentRank==0&&member.Score==0&&member.Access?.Count==0&&member.Lock?.Count==0&&
                    Organizations.Manager.AllMembers.TryGetValue(r.OrgId,out var list)&&list.Count==1&&ReferenceEquals(list[0],member)&&OrganizationCreationStore.Reconcile(db,r))continue;
                Quarantine(r);
            }
        }
    }
}
