using System;
using System.Collections.Generic;
using System.Linq;
using Database;
using LinqToDB;
using Localization;
using NeptuneEvo.Character;
using NeptuneEvo.Handles;
using NeptuneEvo.Organizations.Models;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using NeptuneEvo.Table.Models;
using Newtonsoft.Json;
using Redage.SDK;

namespace NeptuneEvo.Organizations.Player
{
    public static class Repository
    {
        public static void Init(ExtPlayer player)
        {
            try
            {
                var memberOrganizationData = Manager.GetOrganizationMemberData(player.GetUUID());
                if (memberOrganizationData == null)
                    return;
                
                var organizationData = Manager.GetOrganizationData(memberOrganizationData.Id);
                if (organizationData == null) 
                    return;

                memberOrganizationData.SetPlayerId(player.Id);
                
                player.SetOrganizationData(memberOrganizationData);
                
                player.SetSharedData("organization", memberOrganizationData.Id);
                if(organizationData.OwnerUUID == player.GetUUID()) 
                    player.SetSharedData("leader", true);
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
        }

        public static void DisconnectOrganization(this ExtPlayer player)
        {
            var memberOrganizationData = Manager.GetOrganizationMemberData(player.GetUUID());
            if (memberOrganizationData == null)
                return;
                
            memberOrganizationData.SetPlayerId();
            memberOrganizationData.IsSave = true;
        }
        
        public static void AddOrganizationMemberData(this ExtPlayer player,int orgId,int rank=0)
        {
            if(player==null)return;
            lock(Manager.MembershipGate)
            try
            {
                var c=player.GetCharacterData();var org=Manager.GetOrganizationData(orgId);
                if(c==null||org==null||!org.Status||NeptuneEvo.Core.OrganizationCreation.IsActorPending(c.UUID)||NeptuneEvo.Core.OrganizationDissolution.IsActorPending(c.UUID)||Manager.GetOrganizationMemberData(c.UUID)!=null)return;
                var date=DateTime.Now;date=date.AddTicks(-(date.Ticks%TimeSpan.TicksPerSecond));
                if(!Manager.AllMembers.ContainsKey(orgId))Manager.AllMembers.Add(orgId,new List<OrganizationMemberData>());
                var member=new OrganizationMemberData{UUID=c.UUID,Name=player.GetName(),Id=orgId,Rank=(byte)rank,Date=date,LastLoginDate=date};
                Manager.AllMembers[orgId].Add(member);
                Init(player);
                // Legacy invitation remains a separate writer, but a queued INSERT may
                // not resurrect a removed/disbanded exact membership.
                Trigger.SetTask(()=>
                {
                    lock(Manager.MembershipGate)
                    try
                    {
                        if(!ReferenceEquals(Manager.GetOrganizationData(orgId),org)||!org.Status||!ReferenceEquals(Manager.GetOrganizationMemberData(member.UUID,orgId),member))return;
                        using var db=new ServerBD("MainDB");using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                        var rows=db.Organizations.Where(o=>o.Organization==orgId&&o.Status==1);
                        if(rows.Set(o=>o.OwnerUUID,o=>o.OwnerUUID).Update()!=1||db.Orgranks.Any(m=>m.Uuid==member.UUID))return;
                        db.Insert(new Orgranks{Uuid=member.UUID,Name=member.Name,Id=orgId,Rank=(sbyte)rank,Avatar="",Access="[]",@lock="[]",Date=date,LastLoginDate=date,Time="{}",Tasks="[]"});tx.Commit();
                    }
                    catch(Exception e){Debugs.Repository.Exception(e);}
                });
            }
            catch(Exception e){Debugs.Repository.Exception(e);}
        }
        public static void RemoveOrganizationMemberData(this ExtPlayer player, bool isBdDell = true)
        {
            var memberOrganizationData = Manager.GetOrganizationMemberData(player.GetUUID());
            if (memberOrganizationData == null)
                return;

            RemoveOrganizationMemberData(memberOrganizationData.Id, memberOrganizationData.UUID, isBdDell);
        }
        public static void RemoveOrganizationMemberData(int orgId,int uuid,bool isBdDell=true)
        {
            if(NeptuneEvo.Core.OrganizationCreation.IsOrgPending(orgId)||NeptuneEvo.Core.OrganizationCreation.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationDissolution.IsOrgPending(orgId)||NeptuneEvo.Core.OrganizationDissolution.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationFleetPurchase.IsOrgPending(orgId)||NeptuneEvo.Core.OrganizationFleetPurchase.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationUpgrade.IsOrgPending(orgId)||NeptuneEvo.Core.OrganizationUpgrade.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationOptions.IsOrgPending(orgId)||NeptuneEvo.Core.OrganizationOptions.IsActorPending(uuid))return;
            lock(Manager.MembershipGate)
            try
            {
                var member=Manager.GetOrganizationMemberData(uuid,orgId);if(member==null)return;
                Manager.RemoveOrganizationMemberData(uuid,orgId);
                var player=Main.GetPlayerByUUID(uuid);
                // Never detach an unrelated replacement membership/session.
                if(player!=null&&ReferenceEquals(player.GetOrganizationMemberData(),member))
                {
                    player.SetSharedData("organization",0);player.SetSharedData("leader",false);player.SetOrganizationData();
                    Trigger.ClientEvent(player,"LeaveRadio");Chars.Repository.isRadio(player);
                    if(player.GetCharacterData()?.InsideOrganizationID==orgId)Manager.RemovePlayer(player);
                }
                if(isBdDell)
                {
                    var joined=member.Date.AddTicks(-(member.Date.Ticks%TimeSpan.TicksPerSecond));
                    Trigger.SetTask(()=>
                    {
                        lock(Manager.MembershipGate)
                        try
                        {
                            if(Manager.GetOrganizationMemberData(uuid,orgId)!=null)return; // replacement must not be removed
                            using var db=new ServerBD("MainDB");using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                            var rows=db.Orgranks.Where(v=>v.Uuid==member.UUID&&v.Id==member.Id&&v.Date==joined&&v.Name==member.Name);
                            if(rows.Count()==1&&rows.Delete()==1)tx.Commit();
                        }
                        catch(Exception e){Debugs.Repository.Exception(e);}
                    });
                }
            }
            catch(Exception e){Debugs.Repository.Exception(e);}
        }

        public static OrganizationMemberData GetOrganizationMemberData(this ExtPlayer player)
        {
            if (player != null)
                return player.OrganizationData;
            
            return null;
        }
        public static OrganizationData GetOrganizationData(this ExtPlayer player)
        {
            var memberOrganizationData = player.GetOrganizationMemberData();

            if (memberOrganizationData != null)
                return Manager.GetOrganizationData(memberOrganizationData.Id);

            return null;
        }
        public static string GetOrganizationName(this ExtPlayer player)
        {
            var organizationData = player.GetOrganizationData();
            if (organizationData != null)
                return organizationData.Name;

            return String.Empty;
        }
        public static string GetOrganizationRankName(this ExtPlayer player)
        {
            var memberOrganizationData = player.GetOrganizationMemberData();
            if (memberOrganizationData != null)
                return Manager.GetOrganizationRankName(memberOrganizationData.Id, memberOrganizationData.Rank);

            return String.Empty;
        }

        public static bool IsOrganizationMemberData(this ExtPlayer player) =>
            player.GetOrganizationMemberData() != null;
        
        public static void SetName(string oldName, string newName, bool isSave = true)
        {
            try
            {
                var memberOrganizationData = Manager.GetOrganizationMemberData(oldName);
                if (memberOrganizationData == null)
                    return;

                memberOrganizationData.Name = newName;
                if (isSave)
                    memberOrganizationData.IsSave = true;
                
                var player = Main.GetPlayerByUUID(memberOrganizationData.UUID);

                if (player != null)
                {
                    memberOrganizationData = player.GetOrganizationMemberData();

                    if (memberOrganizationData != null)
                        memberOrganizationData.Name = newName;
                }
            }
            catch (Exception e)
            {
                Debugs.Repository.Exception(e);
            }
        }
        public static bool SetRank(int orgId, int uuid, int newRank, bool isSave = true)
        {
            
            var memberOrganizationData = Manager.GetOrganizationMemberData(uuid, orgId);
            if (memberOrganizationData == null)
                return false;

            if (memberOrganizationData.Rank == newRank)
                return false;
            
            memberOrganizationData.Rank = (byte) newRank;
            if (isSave)
                memberOrganizationData.IsSave = true;
            
            var player = Main.GetPlayerByUUID(uuid);

            if (player != null)
            {
                memberOrganizationData = player.GetOrganizationMemberData();

                if (memberOrganizationData != null)
                    memberOrganizationData.Rank = (byte) newRank;
            }
            
            return true;
        }

        public static void UpdateAccess(int orgId, int uuid,  List<RankToAccess> access, List<RankToAccess> locks, bool isSave = true)
        {
            var memberOrganizationData = Manager.GetOrganizationMemberData(uuid, orgId);
            if (memberOrganizationData == null)
                return;

            memberOrganizationData.Access = access;
            memberOrganizationData.Lock = locks;
            if (isSave)
                memberOrganizationData.IsSave = true;
            
            var player = Main.GetPlayerByUUID(uuid);

            if (player != null)
            {
                memberOrganizationData = player.GetOrganizationMemberData();

                if (memberOrganizationData != null)
                {
                    memberOrganizationData.Access = access;
                    memberOrganizationData.Lock = locks;
                }
            }
        }
        public static bool SetDepartment(int orgId, int uuid, int departmentId, int rank, bool isSave = true)
        {
            var memberOrganizationData = Manager.GetOrganizationMemberData(uuid, orgId);
            if (memberOrganizationData == null)
                return false;
            
            if (memberOrganizationData.DepartmentId == departmentId && memberOrganizationData.DepartmentRank == rank)
                return false;

            memberOrganizationData.DepartmentId = departmentId;
            memberOrganizationData.DepartmentRank = rank;
            if (isSave)
                memberOrganizationData.IsSave = true;

            var player = Main.GetPlayerByUUID(uuid);

            if (player != null)
            {
                memberOrganizationData = player.GetOrganizationMemberData();

                if (memberOrganizationData != null)
                {
                    memberOrganizationData.DepartmentId = departmentId;
                    memberOrganizationData.DepartmentRank = rank;
                }
            }

            return true;
        }
        
        //
        
        public static bool IsOrganizationAccess(this ExtPlayer player, RankToAccess command, bool notify = true)
        {
            try
            {
                var memberOrganizationData = player.GetOrganizationMemberData();
                if (memberOrganizationData == null)
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                var organizationData = Manager.GetOrganizationData(memberOrganizationData.Id);
                if (organizationData == null) 
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                //Владелец
                
                if (organizationData.OwnerUUID == player.GetUUID() && organizationData.DefaultAccess.Contains(command)) 
                    return true;
                        
                //Персональный
                
                if (memberOrganizationData.Access.Contains(command)) 
                    return true;
                
                if (memberOrganizationData.Lock.Contains(command)) 
                {
                    if (notify) 
                        Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, $"Вы не состоите в семье", 3000);
                    
                    return false;
                }
                
                //Отряд

                var departmentId = memberOrganizationData.DepartmentId;

                if (organizationData.Departments.ContainsKey(departmentId))
                {
                    var departmentRank = memberOrganizationData.DepartmentRank;
                    var departmentData = organizationData.Departments[departmentId];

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
                
                var rank = memberOrganizationData.Rank;
                if (organizationData.Ranks.ContainsKey(rank) && organizationData.Ranks[rank].Access.Contains(command))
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
        
        
        public static bool IsOrganizationDepartmentAccess(this ExtPlayer player, int departmentId, int rank)
        {
            var memberOrganizationData = player.GetOrganizationMemberData();
            if (memberOrganizationData == null)
                return false;
                        
            var organizationData = Manager.GetOrganizationData(memberOrganizationData.Id);
            if (organizationData == null)    
                return false; 
            
            if (organizationData.IsLeader(memberOrganizationData.UUID))
                return true;
            
            if (!organizationData.Departments.ContainsKey(departmentId))
                return false;
            
            if (memberOrganizationData.DepartmentId == departmentId && memberOrganizationData.DepartmentRank >= rank)
                return true;

            return false;
        }
        
        public static void SetAvatar(int orgId, int uuid, string png)
        {
            var memberOrganizationData = Manager.GetOrganizationMemberData(uuid, orgId);
            if (memberOrganizationData == null)
                return;
            
            memberOrganizationData.Avatar = png;
            memberOrganizationData.IsSave = true;

            var player = Main.GetPlayerByUUID(uuid);

            if (player != null)
            {
                memberOrganizationData = player.GetOrganizationMemberData();

                if (memberOrganizationData != null)
                    memberOrganizationData.Avatar = png;
            }
        }
        public static void UpdateOrganizationTime(this ExtPlayer player)
        {
            var memberOrganizationData = player.GetOrganizationMemberData();
            if (memberOrganizationData == null)
                return;
            
            DateTime now = DateTime.Now;
            int thisday = now.Day;
            int thismonth = now.Month;
            int thisyear = now.Year;

            if (memberOrganizationData.Time.Year != thisyear)
            {
                memberOrganizationData.Time.Year = thisyear;
                memberOrganizationData.Time.YearTime = 0;
            }
            
            if (memberOrganizationData.Time.Month != thismonth)
            {
                memberOrganizationData.Time.Month = thismonth;
                memberOrganizationData.Time.MonthTime = 0;
            }
            
            if (memberOrganizationData.Time.Day != thisday)
            {
                memberOrganizationData.Time.Day = thisday;
                memberOrganizationData.Time.TodayTime = 0;
            }
            
            if (memberOrganizationData.Time.Week != Main.WeekInfo)
            {
                memberOrganizationData.Time.Week = Main.WeekInfo;
                memberOrganizationData.Time.WeekTime = 0;
            }

            memberOrganizationData.Time.TotalTime++;
            memberOrganizationData.Time.TodayTime++;
            memberOrganizationData.Time.WeekTime++;
            memberOrganizationData.Time.MonthTime++;
            memberOrganizationData.Time.YearTime++;

            var time = memberOrganizationData.Time;
            
            memberOrganizationData = Manager.GetOrganizationMemberData(memberOrganizationData.UUID, memberOrganizationData.Id);
            if (memberOrganizationData == null)
                return;
            
            memberOrganizationData.Time = time;
        }
    }
}