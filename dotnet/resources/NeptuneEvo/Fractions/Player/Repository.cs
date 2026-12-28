using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using LinqToDB;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Fractions.LSNews;
using NeptuneEvo.Fractions.Models;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Table.Models;
using NeptuneEvo.Table.Tasks.Player;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Fractions.Player
{
    public static class Repository
    {
        public static void Init(ExtPlayer player)
        {
            lock(Manager.MembershipGate)
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var characterData = player.GetCharacterData();
                if (characterData == null) 
                    return;
                
                if(Manager.IsMembershipBlocked(player.GetUUID()))return;
                var memberFractionData = Manager.GetFractionMemberData(player.GetUUID());
                if (memberFractionData == null)
                    return;
                
                var fractionData = Manager.GetFractionData(memberFractionData.Id);
                if (fractionData == null)
                    return;
                
                memberFractionData.SetPlayerId(player.Id);
                
                var ranksData = fractionData.Ranks;

                if (memberFractionData.Rank > fractionData.LeaderRank())
                {
                    memberFractionData.Rank = 1;
                    memberFractionData.IsSave=true;
                }
                
                player.SetFractionData(memberFractionData);
                
                player.SetSharedData("fraction", memberFractionData.Id);
                if(memberFractionData.Rank == fractionData.LeaderRank()) 
                    player.SetSharedData("leader", true);

                //
                
                if (memberFractionData.Id == (int) Models.Fractions.ARMY){
                    //player.Eval("mp.game.ui.setMinimapComponent(15, true, -1);");
                }
                else if (memberFractionData.Id == (int) Models.Fractions.LSNEWS){
                    LsNewsSystem.onLSNPlayerLoad(player);
                }

                if (characterData.OnDutyName != String.Empty)
                {
                    sessionData.WorkData.OnDutyName = characterData.OnDutyName;
                    Manager.SetSkin(player);
                }

                if (Configs.IsFractionPolic(memberFractionData.Id))
                {
                    lock (Police.WantedVehicles)
                    {
                        if (Police.WantedVehicles.Count >= 1)
                        {
                            foreach (string numb in Police.WantedVehicles.Keys) 
                                Trigger.ClientEvent(player, "setVehiclesWanted", numb);
                        }
                    }
                }
                
                //
                
                player.InitTableFraction(JsonConvert.SerializeObject(player.FractionTasksData));
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
        }

        public static void DisconnectFraction(this ExtPlayer player)
        {
            lock(Manager.MembershipGate)
            {
                var memberFractionData = Manager.GetFractionMemberData(player.GetUUID());
                if (memberFractionData == null)
                    return;
                
                memberFractionData.SetPlayerId();
                memberFractionData.IsSave = true;
            }
        }
        
        public static bool AddFractionMemberData(this ExtPlayer player,int fracId,int rank=0)
        {
            lock(Manager.MembershipGate)
            {
                var sessionData=player.GetSessionData();var characterData=player.GetCharacterData();
                if(sessionData==null||characterData==null||Manager.IsMembershipBlocked(characterData.UUID)||
                    !Manager.AllMembers.TryGetValue(fracId,out var members)||rank<0||rank>byte.MaxValue||
                    Manager.GetFractionData(fracId)?.Ranks.ContainsKey(rank)!=true)return false;
                string name=player.GetName();int uuid=characterData.UUID;
                bool started=false;
                try
                {
                    using var db=new ServerBD("MainDB");
                    if(!Manager.TryMembershipSnapshot(db,uuid,name,out var current,out _)||current!=null)return false;
                    var date=DateTime.Now;date=date.AddTicks(-(date.Ticks%TimeSpan.TicksPerSecond));
                    var member=new FractionMemberData{UUID=uuid,Name=name,Id=fracId,Rank=(byte)rank,Date=date,
                        LastLoginDate=date,TasksData=sessionData.TasksData};
                    var row=new Fracranks{Uuid=uuid,Name=name,Id=fracId,Rank=rank,Avatar="",Access="[]",@lock="[]",
                        Date=date,LastLoginDate=date,Time="{}",Tasks=JsonConvert.SerializeObject(member.TasksData)};
                    started=true;
                    if(!NeptuneEvo.Database.FractionMembershipStore.Add(db,row))return false;
                    members.Add(member);
                    characterData.OnDutyName=String.Empty;
                    UpdateData.Work(player,0);
                    Init(player);
                    return true;
                }
                catch(Exception e)
                {
                    if(started)Manager.BlockMembership(uuid);
                    Debugs.Repository.Exception(e);return false;
                }
            }
        }

        public static bool RemoveFractionMemberData(this ExtPlayer player,bool isBdDell=true)
        {
            lock(Manager.MembershipGate)
            {
                var member=Manager.GetFractionMemberData(player.GetUUID());
                return member!=null&&RemoveFractionMemberData(member.Id,member.UUID,isBdDell);
            }
        }

        public static bool RemoveFractionMemberData(int fracId,int uuid,bool isBdDell=true)
        {
            lock(Manager.MembershipGate)
            {
                if(!isBdDell||Manager.IsMembershipBlocked(uuid))return false;
                bool started=false;
                try
                {
                    if(!Main.PlayerNames.TryGetValue(uuid,out var name))return false;
                    using var db=new ServerBD("MainDB");
                    if(!Manager.TryMembershipSnapshot(db,uuid,name,out var member,out var row)||member==null||member.Id!=fracId)return false;
                    started=true;
                    if(!NeptuneEvo.Database.FractionMembershipStore.Remove(db,row))return false;
                    if(!PublishRemoved(member))throw new InvalidOperationException("Committed membership cache changed.");
                    return true;
                }
                catch(Exception e)
                {
                    if(started)Manager.BlockMembership(uuid);
                    Debugs.Repository.Exception(e);return false;
                }
            }
        }

        internal static bool PublishRemoved(FractionMemberData member)
        {
            if(!Manager.PublishRemovedMembership(member))return false;
            var player=Main.GetPlayerByUUID(member.UUID);
            if(player!=null)
            {
                var sessionData=player.GetSessionData();
                if(sessionData!=null)
                {
                    if(player.FractionData!=null&&!ReferenceEquals(player.FractionData,member))return false;
                    player.SetSharedData("fraction",0);player.SetSharedData("leader",false);
                    player.SetFractionData();
                    sessionData.WorkData.OnDuty=false;sessionData.WorkData.OnDutyName=String.Empty;
                    var character=player.GetCharacterData();if(character!=null)character.OnDutyName=String.Empty;
                    sessionData.TasksData=member.TasksData;
                    Trigger.ClientEvent(player,"LeaveRadio");Chars.Repository.isRadio(player);
                }
            }
            return true;
        }

        public static FractionMemberData GetFractionMemberData(this ExtPlayer player)
        {
            if (player != null&&player.FractionData!=null&&!Manager.IsMembershipBlocked(player.FractionData.UUID))
                return player.FractionData;
            
            return null;
        }
        
        public static int GetFractionId(this ExtPlayer player)
        {
            var memberFractionData = player.GetFractionMemberData();
            if (memberFractionData != null)
                return memberFractionData.Id;
            
            return (int) Fractions.Models.Fractions.None;
        }
        public static FractionData GetFractionData(this ExtPlayer player)
        {
            var memberFractionData = player.GetFractionMemberData();

            if (memberFractionData != null)
                return Manager.GetFractionData(memberFractionData.Id);

            return null;
        }
        public static string GetFractionName(this ExtPlayer player)
        {
            var memberFractionData = player.GetFractionMemberData();
            if (memberFractionData != null)
                return Manager.FractionNames[memberFractionData.Id];

            return String.Empty;
        }

        public static string GetFractionRankName(this ExtPlayer player)
        {
            var memberFractionData = player.GetFractionMemberData();
            if (memberFractionData != null)
            {
                var fractionData = Manager.GetFractionData(memberFractionData.Id);
                if (fractionData != null)
                    return fractionData.Ranks[memberFractionData.Rank].Name;
            }

            return LangFunc.GetText(LangType.Ru, DataName.No); //String.Empty;
        }
        
        public static bool IsFractionMemberData(this ExtPlayer player) =>
            player.GetFractionMemberData() != null;

        public static bool IsFractionLeader(this ExtPlayer player, int fracId = (int) Fractions.Models.Fractions.None)
        {
            
            var memberFractionData = player.GetFractionMemberData();
            if (memberFractionData != null)
            {
                var fractionData = Manager.GetFractionData(memberFractionData.Id);
                if (fractionData != null)
                {

                    if (fracId != (int) Fractions.Models.Fractions.None && fracId != memberFractionData.Id)
                        return false;

                    return fractionData.IsLeader(memberFractionData.Rank);
                }
            }
                
            return false;
        }
        public static void SetName(string oldName, string newName, bool isSave = true)
        {
            lock(Manager.MembershipGate)
            try
            {
                var memberFractionData = Manager.GetFractionMemberData(oldName);
                if (memberFractionData == null||Manager.IsMembershipBlocked(memberFractionData.UUID))
                    return;
                
                memberFractionData.Name = newName;
                if (isSave)
                    memberFractionData.IsSave = true;
                
                var player = Main.GetPlayerByUUID(memberFractionData.UUID);

                if (player != null)
                {
                    memberFractionData = player.GetFractionMemberData();

                    if (memberFractionData != null)
                        memberFractionData.Name = newName;
                }
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
        }
        public static bool SetRank(int fracId, int uuid, int newRank, bool isSave = true)
        {
            lock(Manager.MembershipGate)
            {
                if(Manager.IsMembershipBlocked(uuid)||newRank<0||newRank>byte.MaxValue)return false;
            
                var memberFractionData = Manager.GetFractionMemberData(uuid, fracId);
                if (memberFractionData == null)
                    return false;

                if (memberFractionData.Rank == newRank)
                    return false;
            
                memberFractionData.Rank = (byte) newRank;
                if (isSave)
                    memberFractionData.IsSave = true;
            
                var player = Main.GetPlayerByUUID(uuid);

                if (player != null)
                {
                    memberFractionData = player.GetFractionMemberData();

                    if (memberFractionData != null)
                        memberFractionData.Rank = (byte) newRank;
                }
            
                return true;
            }
        }
        public static void UpdateAccess(int fracId, int uuid,  List<RankToAccess> access, List<RankToAccess> locks, bool isSave = true)
        {
            lock(Manager.MembershipGate)
            {
                if(Manager.IsMembershipBlocked(uuid))return;
                var memberFractionData = Manager.GetFractionMemberData(uuid, fracId);
                if (memberFractionData == null)
                    return;

                memberFractionData.Access = access;
                memberFractionData.Lock = locks;
                if (isSave)
                    memberFractionData.IsSave = true;
            
                var player = Main.GetPlayerByUUID(uuid);

                if (player != null)
                {
                    memberFractionData = player.GetFractionMemberData();

                    if (memberFractionData != null)
                    {
                        memberFractionData.Access = access;
                        memberFractionData.Lock = locks;
                    }
                }
            }
        }
        public static bool SetDepartment(int fracId, int uuid, int departmentId, int rank, bool isSave = true)
        {
            lock(Manager.MembershipGate)
            {
                if(Manager.IsMembershipBlocked(uuid))return false;
                var memberFractionData = Manager.GetFractionMemberData(uuid, fracId);
                if (memberFractionData == null)
                    return false;
            
                if (memberFractionData.DepartmentId == departmentId && memberFractionData.DepartmentRank == rank)
                    return false;

                memberFractionData.DepartmentId = departmentId;
                memberFractionData.DepartmentRank = rank;
                if (isSave)
                    memberFractionData.IsSave = true;

                var player = Main.GetPlayerByUUID(uuid);

                if (player != null)
                {
                    memberFractionData = player.GetFractionMemberData();

                    if (memberFractionData != null)
                    {
                        memberFractionData.DepartmentId = departmentId;
                        memberFractionData.DepartmentRank = rank;
                    }
                }

                return true;
            }
        }
        public static bool IsFractionAccess(this ExtPlayer player, RankToAccess command, bool notify = true)
        {
            try
            {
                var memberFractionData = player.GetFractionMemberData();
                if (memberFractionData == null)
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                var fractionData = Manager.GetFractionData(memberFractionData.Id);
                if (fractionData == null) 
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                //Владелец
                
                if (fractionData.IsLeader(memberFractionData.Rank) && fractionData.DefaultAccess.Contains(command))
                    return true;
                        
                //Персональный
                
                if (memberFractionData.Access.Contains(command)) 
                    return true;
                
                if (memberFractionData.Lock.Contains(command))
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                //Отряд

                var departmentId = memberFractionData.DepartmentId;
                var departmentRank = memberFractionData.DepartmentRank;

                if (fractionData.Departments.ContainsKey(departmentId))
                {
                    var departmentData = fractionData.Departments[departmentId];

                    if (departmentData.Ranks.ContainsKey(departmentRank))
                    {
                        var departmentDataRank = departmentData.Ranks[departmentRank];
                     
                        if (departmentDataRank.Access.Contains(command)) 
                            return true;
                
                        if (departmentDataRank.Lock.Contains(command)) 
                        {
                            if (notify) 
                                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                            return false;
                        }
                    }
                }
                
                //Ранг
                
                var rank = memberFractionData.Rank;
                if (fractionData.Ranks.ContainsKey(rank) && fractionData.Ranks[rank].Access.Contains(command))
                    return true;
                
                if (notify) 
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NoDostup), 3000);
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
            return false;
        }

        public static bool IsFractionDepartmentAccess(this ExtPlayer player, int departmentId, int rank)
        {
            var memberFractionData = player.GetFractionMemberData();
            if (memberFractionData == null)
                return false;
                        
            var fractionData = Manager.GetFractionData(memberFractionData.Id);
            if (fractionData == null)    
                return false; 
            
            if (fractionData.IsLeader(memberFractionData.Rank))
                return true;
            
            if (!fractionData.Departments.ContainsKey(departmentId))
                return false;
            
            if (memberFractionData.DepartmentId == departmentId && memberFractionData.DepartmentRank >= rank)
                return true;

            return false;
        }
        
        public static void SetAvatar(int fracId, int uuid, string png)
        {
            lock(Manager.MembershipGate)
            {
                if(Manager.IsMembershipBlocked(uuid))return;
                var memberFractionData = Manager.GetFractionMemberData(uuid, fracId);
                if (memberFractionData == null)
                    return;
            
                memberFractionData.Avatar = png;
                memberFractionData.IsSave = true;

                var player = Main.GetPlayerByUUID(uuid);

                if (player != null)
                {
                    memberFractionData = player.GetFractionMemberData();

                    if (memberFractionData != null)
                        memberFractionData.Avatar = png;
                }
            }
        }
        
        public static void UpdateFractionTime(this ExtPlayer player)
        {
            lock(Manager.MembershipGate)
            {
                var memberFractionData = player.GetFractionMemberData();
                if (memberFractionData == null)
                    return;
            
                DateTime now = DateTime.Now;
                int thisday = now.Day;
                int thismonth = now.Month;
                int thisyear = now.Year;

                if (memberFractionData.Time.Year != thisyear)
                {
                    memberFractionData.Time.Year = thisyear;
                    memberFractionData.Time.YearTime = 0;
                }
            
                if (memberFractionData.Time.Month != thismonth)
                {
                    memberFractionData.Time.Month = thismonth;
                    memberFractionData.Time.MonthTime = 0;
                }
            
                if (memberFractionData.Time.Day != thisday)
                {
                    memberFractionData.Time.Day = thisday;
                    memberFractionData.Time.TodayTime = 0;
                }
            
                if (memberFractionData.Time.Week != Main.WeekInfo)
                {
                    memberFractionData.Time.Week = Main.WeekInfo;
                    memberFractionData.Time.WeekTime = 0;
                }

                memberFractionData.Time.TotalTime++;
                memberFractionData.Time.TodayTime++;
                memberFractionData.Time.WeekTime++;
                memberFractionData.Time.MonthTime++;
                memberFractionData.Time.YearTime++;

                var time = memberFractionData.Time;
            
                memberFractionData = Manager.GetFractionMemberData(memberFractionData.UUID, memberFractionData.Id);
                if (memberFractionData == null)
                    return;
            
                memberFractionData.Time = time;
                memberFractionData.IsSave=true;
            }
        }
    }
}