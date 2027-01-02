using System;
using System.Collections.Generic;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character;
using NeptuneEvo.Core;
using NeptuneEvo.Handles;
using NeptuneEvo.Houses;
using Newtonsoft.Json;

namespace NeptuneEvo.Players.Phone.Property
{
    public class Repository
    {
        public static void LoadProperty(ExtPlayer player, int request)
        {
            if(player==null||!player.Exists||request<=0)return;
            try
            {
                var session=player.GetSessionData();
                var account=player.GetAccountData();
                var character=player.GetCharacterData();
                if(session==null||account==null||character==null||!session.IsConnect||!session.LoggedIn||!character.IsSpawned||
                   !ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player))
                {Trigger.ClientEvent(player,"client.phone.propertyError",request);return;}
                if(!session.PropertyReadRequests.TryStart(Environment.TickCount64,out _))
                {Trigger.ClientEvent(player,"client.phone.propertyError",request);return;}
                lock(Character.Change.Repository.Gate)
                {
                    if(!player.Exists||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetAccountData(),account)||
                       !ReferenceEquals(player.GetCharacterData(),character)||!session.IsConnect||!session.LoggedIn||!character.IsSpawned||
                       session.Name!=player.Name||!ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player))
                    {if(player.Exists)Trigger.ClientEvent(player,"client.phone.propertyError",request);return;}
                    var rows=new List<List<object>>();
                    var house=HouseManager.GetHouse(player);
                    if(house!=null&&(house.Owner==session.Name||house.Roommates.ContainsKey(session.Name)))
                        rows.Add(new List<object>{0,house.Owner==session.Name,house.ID});
                    var seen=new HashSet<int>();
                    foreach(var id in character.BizIDs)
                    {
                        if(seen.Add(id)&&BusinessManager.BizList.TryGetValue(id,out var biz)&&biz!=null&&!biz.IsDeleted&&biz.Owner==session.Name)
                            rows.Add(new List<object>{1,true,id});
                    }
                    Trigger.ClientEvent(player,"client.phone.propertyInit",JsonConvert.SerializeObject(rows),character.UUID,request);
                }
            }
            catch{if(player.Exists)Trigger.ClientEvent(player,"client.phone.propertyError",request);}
        }
    }
}
