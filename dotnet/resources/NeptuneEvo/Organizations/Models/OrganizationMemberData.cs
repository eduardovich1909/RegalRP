using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Players.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.Organizations.Models
{
    public class OrganizationMemberData : MemberData
    {
        public Task Save(ServerBD db)
        {
            lock(Manager.MembershipGate)
            {
                if(!IsSave||NeptuneEvo.Core.OrganizationCreation.IsOrgPending(Id)||NeptuneEvo.Core.OrganizationDissolution.IsOrgPending(Id)||NeptuneEvo.Core.OrganizationFleetPurchase.IsOrgPending(Id)||NeptuneEvo.Core.OrganizationUpgrade.IsOrgPending(Id)||NeptuneEvo.Core.OrganizationOptions.IsOrgPending(Id)||NeptuneEvo.Core.OrganizationLeader.IsOrgPending(Id)||!ReferenceEquals(Manager.GetOrganizationMemberData(UUID,Id),this))return Task.CompletedTask;
                try
                {
                    IsSave=false;
                    var joined=Date.AddTicks(-(Date.Ticks%TimeSpan.TicksPerSecond));
                    using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                    var rows=db.Orgranks.Where(f=>f.Uuid==UUID&&f.Id==Id&&f.Date==joined&&f.Name==Name);
                    if(rows.Count()!=1){IsSave=true;return Task.CompletedTask;}
                    int affected=rows.Set(f=>f.Rank,Rank).Set(f=>f.Avatar,Avatar).Set(f=>f.DepartmentId,DepartmentId).Set(f=>f.DepartmentRank,DepartmentRank)
                        .Set(f=>f.Access,JsonConvert.SerializeObject(Access)).Set(f=>f.@lock,JsonConvert.SerializeObject(Lock)).Set(f=>f.Score,Score)
                        .Set(f=>f.LastLoginDate,DateTime.Now).Set(f=>f.Time,JsonConvert.SerializeObject(Time)).Set(f=>f.Tasks,JsonConvert.SerializeObject(TasksData)).Update();
                    if(affected!=1){IsSave=true;return Task.CompletedTask;}
                    tx.Commit();
                }
                catch(Exception e){IsSave=true;Debugs.Repository.Exception(e);}
                return Task.CompletedTask;
            }
        }
    }
}