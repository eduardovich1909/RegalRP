using System;
using System.Linq;
using System.Threading;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Player;
using NeptuneEvo.Players;
using Newtonsoft.Json;

namespace NeptuneEvo.Organizations.Tablet
{
    public sealed class Overview : Script
    {
        [RemoteEvent("server.tablet.family.load")]
        public void Load(ExtPlayer player, int tabletSession, int request)
        {
            if(player==null||!player.Exists||tabletSession<=0||request<=0)return;
            var session=player.GetSessionData();
            var account=player.GetAccountData();
            var character=player.GetCharacterData();
            if(session==null||account==null||character==null||!session.IsConnect||!session.LoggedIn||!character.IsSpawned||
               !ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player))return;
            int actor=character.UUID;
            void Reply(int id, string body)=>Trigger.ClientEvent(player,"client.tablet.family.result",tabletSession,request,actor,id,body);
            bool Current()=>player.Exists&&ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetAccountData(),account)&&
                ReferenceEquals(player.GetCharacterData(),character)&&session.IsConnect&&session.LoggedIn&&character.IsSpawned&&
                session.Name==player.Name&&ReferenceEquals(Main.GetPlayerByUUID(actor),player);
            try
            {
                if(!session.FamilyTabletReadRequests.TryStart(Environment.TickCount64,out _)){if(Current())Reply(-1,"null");return;}
                lock(Character.Change.Repository.Gate)
                {
                    if(!Current())return;
                    if(!Monitor.TryEnter(Manager.MembershipGate)){Reply(-1,"null");return;}
                    try
                    {
                        var member=player.GetOrganizationMemberData();
                        if(member==null){Reply(Manager.GetOrganizationMemberData(actor)==null?0:-1,"null");return;}
                        var org=Manager.GetOrganizationData(member.Id);
                        if(org==null||!org.Status||member.UUID!=actor||!ReferenceEquals(Manager.GetOrganizationMemberData(actor,member.Id),member)||
                           !Manager.AllMembers.TryGetValue(member.Id,out var members)){Reply(-1,"null");return;}
                        string Rank(int rank)=>org.Ranks.TryGetValue(rank,out var data)?data.Name:"";
                        var rows=members.OrderByDescending(m=>m.PlayerId!=-1).ThenByDescending(m=>m.Rank).ThenBy(m=>m.UUID)
                            .Select(m=>new{id=m.UUID,name=m.Name,rank=Rank(m.Rank),online=m.PlayerId!=-1}).ToArray();
                        var body=JsonConvert.SerializeObject(new{id=org.Id,name=org.Name,role=Rank(member.Rank),balance=org.Money,
                            warehouse=org.Stock,officeUpgrade=org.OfficeUpgrade,members=rows});
                        if(Current()&&ReferenceEquals(player.GetOrganizationMemberData(),member)&&ReferenceEquals(Manager.GetOrganizationData(member.Id),org))Reply(org.Id,body);
                    }
                    finally{Monitor.Exit(Manager.MembershipGate);}
                }
            }
            catch{if(Current())Reply(-1,"null");}
        }
    }
}
