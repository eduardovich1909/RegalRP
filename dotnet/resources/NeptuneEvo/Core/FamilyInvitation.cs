using System;
using System.Threading;
using System.Linq;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Handles;
using NeptuneEvo.Functions;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using Redage.SDK;
using Manager=NeptuneEvo.Organizations.Manager;

namespace NeptuneEvo.Core
{
    // Scope and authorize the existing family invitation. The durable membership
    // writer remains the existing domain operation, not a second tablet writer.
    internal static class FamilyInvitation
    {
        private static readonly nLog Log=new nLog("FamilyInvitation");
        private static FamilyInviteActor Capture(ExtPlayer p)
        {
            if(p==null||!p.Exists)return null;
            var a=p.GetAccountData();var c=p.GetCharacterData();var s=p.GetSessionData();
            return a!=null&&c!=null&&s!=null&&c.UUID>0?new FamilyInviteActor(c.UUID,p,a,c,s):null;
        }
        private static bool CurrentActor(FamilyInviteActor actor)
        {
            if(actor==null||actor.Entity is not ExtPlayer p||!actor.Matches(Capture(p))||Admin.IsServerStoping)return false;
            var s=p.GetSessionData();var c=p.GetCharacterData();var a=p.GetAccountData();
            return s.IsConnect&&s.LoggedIn&&s.BalanceWritesOpen&&c.IsSpawned&&c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&
                !s.CuffedData.Cuffed&&!s.CreatorData.Inside&&c.DemorganTime<=0&&p.Health>0&&s.Name==p.Name&&a.Chars.Contains(actor.Uuid)&&
                Main.PlayerUUIDs.TryGetValue(p.Name,out int uuid)&&uuid==actor.Uuid&&ReferenceEquals(Main.GetPlayerByUUID(actor.Uuid),p);
        }
        private static bool Near(ExtPlayer sender,ExtPlayer recipient)=>sender!=recipient&&sender.Dimension==recipient.Dimension&&
            sender.GetSessionData().Dimension==recipient.GetSessionData().Dimension&&sender.Position.DistanceTo(recipient.Position)<=3;
        private static bool Eligible(ExtPlayer recipient)
        {
            var target=recipient.GetCharacterData();
            return target!=null&&target.LVL>=1&&target.Warns==0&&!(target.AdminLVL>=1&&target.AdminLVL<=7)&&
                !recipient.IsOrganizationMemberData()&&Manager.GetOrganizationMemberData(target.UUID)==null&&!Manager.HasActiveOwner(target.UUID)&&
                !OrganizationCreation.IsActorPending(target.UUID)&&!OrganizationDissolution.IsActorPending(target.UUID);
        }
        private static bool Current(FamilyInviteScope offer,out ExtPlayer sender,out ExtPlayer recipient,out OrganizationData organization)
        {
            sender=offer?.Inviter.Entity as ExtPlayer;recipient=offer?.Recipient.Entity as ExtPlayer;organization=null;
            if(offer==null||DateTime.UtcNow>=offer.ExpiresUtc||!CurrentActor(offer.Inviter)||!CurrentActor(offer.Recipient)||!Near(sender,recipient)||!Eligible(recipient))return false;
            var member=sender.GetOrganizationMemberData();organization=Manager.GetOrganizationData(offer.OrganizationId);
            return member!=null&&member.UUID==offer.Inviter.Uuid&&member.Id==offer.OrganizationId&&ReferenceEquals(member,offer.InviterMembership)&&
                ReferenceEquals(Manager.GetOrganizationMemberData(offer.Inviter.Uuid,offer.OrganizationId),member)&&
                Manager.AllMembers.Values.Sum(list=>list.Count(row=>row.UUID==offer.Inviter.Uuid))==1&&organization!=null&&organization.Status&&ReferenceEquals(organization,offer.Organization)&&
                organization.Ranks.ContainsKey(0)&&sender.IsOrganizationAccess(RankToAccess.Invite,false);
        }
        private static void Error(ExtPlayer p,string message="Приглашение в семью недействительно. Запросите новое.")
        {if(p!=null&&p.Exists)Notify.Send(p,NotifyType.Error,NotifyPosition.BottomCenter,message,3500);}
        internal static void Offer(ExtPlayer sender,ExtPlayer recipient)
        {
            try
            {
                var inviter=Capture(sender);var guest=Capture(recipient);
                if(inviter==null||guest==null||inviter.Uuid==guest.Uuid||!sender.GetSessionData().FamilyInviteSendRequests.TryStart(Environment.TickCount64,out _))return;
                Trigger.SetMainTask(()=>OfferMain(inviter,guest));
            }
            catch(Exception e){Log.Write($"Family invitation offer: {e.GetType().Name}",nLog.Type.Error);}
        }
        private static void OfferMain(FamilyInviteActor inviter,FamilyInviteActor guest)
        {
            try
            {
                if(!CurrentActor(inviter)||!CurrentActor(guest))return;
                var sender=(ExtPlayer)inviter.Entity;var recipient=(ExtPlayer)guest.Entity;
                lock(Character.Change.Repository.Gate)
                {
                    if(!Monitor.TryEnter(Manager.MembershipGate)){Error(sender,"Повторите приглашение чуть позже.");return;}
                    try
                    {
                        if(!CurrentActor(inviter)||!CurrentActor(guest))return;
                        if(!Near(sender,recipient)){Error(sender,"Игрок слишком далеко от Вас");return;}
                        if(!Eligible(recipient)){Error(sender,"Невозможно пригласить этого игрока в семью");return;}
                        var member=sender.GetOrganizationMemberData();var org=member==null?null:Manager.GetOrganizationData(member.Id);
                        if(org==null||!sender.IsOrganizationAccess(RankToAccess.Invite,false)){Error(sender,"Нет права приглашать в семью");return;}
                        var offer=new FamilyInviteScope(inviter,guest,org.Id,org,member,DateTime.UtcNow);
                        if(!Current(offer,out _,out _,out _)){Error(sender);return;}
                        recipient.GetSessionData().FamilyInviteSlot.Replace(offer);
                        Trigger.ClientEvent(recipient,"openDialog","FamilyInvite:"+offer.Token.ToString("N"),$"{sender.Name} пригласил Вас в семью {org.Name}");
                        Notify.Send(sender,NotifyType.Success,NotifyPosition.BottomCenter,$"Вы пригласили в семью {recipient.Name}",3000);
                    }
                    finally{Monitor.Exit(Manager.MembershipGate);}
                }
            }
            catch(Exception e){Log.Write($"Family invitation offer: {e.GetType().Name}",nLog.Type.Error);}
        }
        internal static void Confirm(ExtPlayer recipient,Guid token,bool yes)
        {
            try
            {
                var guest=Capture(recipient);if(guest==null||token==Guid.Empty)return;
                Trigger.SetMainTask(()=>ConfirmMain(guest,token,yes));
            }
            catch(Exception e){Log.Write($"Family invitation callback: {e.GetType().Name}",nLog.Type.Error);}
        }
        private static void ConfirmMain(FamilyInviteActor guest,Guid token,bool yes)
        {
            var recipient=(ExtPlayer)guest.Entity;
            try
            {
                if(!guest.Matches(Capture(recipient)))return;
                if(!recipient.GetSessionData().FamilyInviteSlot.TryTake(token,guest,DateTime.UtcNow,out var offer)){if(yes)Error(recipient);return;}
                if(!yes)return;
                if(!CurrentActor(offer.Inviter)||!CurrentActor(guest)){Error(recipient);return;}
                int first=Math.Min(offer.Inviter.Uuid,offer.Recipient.Uuid),second=Math.Max(offer.Inviter.Uuid,offer.Recipient.Uuid);
                if(!Character.Load.Events.CharacterRequests.TryEnter(first)){Error(recipient);return;}
                try
                {
                    if(!Character.Load.Events.CharacterRequests.TryEnter(second)){Error(recipient);return;}
                    try
                    {
                        lock(Character.Change.Repository.Gate)
                        {
                            if(!Monitor.TryEnter(Manager.MembershipGate)){Error(recipient);return;}
                            try
                            {
                                if(!Current(offer,out var sender,out _,out var org)){Error(recipient);return;}
                                recipient.AddOrganizationMemberData(offer.OrganizationId);
                                var joined=recipient.GetOrganizationMemberData();
                                if(joined==null||joined.UUID!=offer.Recipient.Uuid||joined.Id!=offer.OrganizationId||
                                   !ReferenceEquals(Manager.GetOrganizationMemberData(offer.Recipient.Uuid,offer.OrganizationId),joined)||
                                   !ReferenceEquals(Manager.GetOrganizationData(offer.OrganizationId),org)||!CurrentActor(offer.Inviter)||!CurrentActor(guest))
                                {Error(recipient,"Вступление не выполнено. Запросите новое приглашение.");return;}
                                EventSys.SendCoolMsg(recipient,"Организация","Добро пожаловать!",LangFunc.GetText(LangType.Ru,DataName.JoinFrac,org.Name),"",8000);
                                Notify.Send(sender,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.AcceptedOrg,recipient.Name),3000);
                                Organizations.Table.Logs.Repository.AddLogs(sender,OrganizationLogsType.Invite,LangFunc.GetText(LangType.Ru,DataName.AcceptedFrac,recipient.Name,offer.Recipient.Uuid));
                                Organizations.Table.Logs.Repository.AddLogs(recipient,OrganizationLogsType.Invite,LangFunc.GetText(LangType.Ru,DataName.InvitedFrac,sender.Name,offer.Inviter.Uuid));
                            }
                            finally{Monitor.Exit(Manager.MembershipGate);}
                        }
                    }
                    finally{Character.Load.Events.CharacterRequests.Exit(second);}
                }
                finally{Character.Load.Events.CharacterRequests.Exit(first);}
            }
            catch(Exception e){Log.Write($"Family invitation confirmation: {e.GetType().Name}",nLog.Type.Error);if(guest.Matches(Capture(recipient)))Error(recipient);}
        }
    }
}
