using System;
using System.Linq;
using System.Threading.Tasks;
using Database;
using LinqToDB;
using NeptuneEvo.Players.Models;
using Newtonsoft.Json;

namespace NeptuneEvo.Fractions.Models
{
    public class FractionMemberData : MemberData
    {
        public DateTime PatrollingTime = DateTime.MinValue;
        
        public Task Save(ServerBD db)
        {
            lock(Manager.MembershipGate)
            try
            {
                if(!IsSave||Manager.IsMembershipBlocked(UUID))return Task.CompletedTask;
                if(!Manager.TryMembershipSnapshot(db,UUID,Name,out var current,out var persisted)||!ReferenceEquals(current,this))
                    return Task.CompletedTask;
                var next=new Fracranks{Uuid=UUID,Name=Name,Id=Id,Date=persisted.Date,Rank=Rank,Avatar=Avatar,
                    DepartmentId=DepartmentId,DepartmentRank=DepartmentRank,Access=JsonConvert.SerializeObject(Access),
                    @lock=JsonConvert.SerializeObject(Lock),Score=Score,LastLoginDate=DateTime.Now,
                    Time=JsonConvert.SerializeObject(Time),Tasks=JsonConvert.SerializeObject(TasksData)};
                // Clear dirty flag before the write so a later mutation sets it
                // again; failed writes keep it dirty.
                IsSave=false;
                if(!NeptuneEvo.Database.FractionMembershipStore.Save(db,persisted,next))IsSave=true;
                else LastLoginDate=next.LastLoginDate;
            }
            catch(Exception e)
            {
                IsSave=true;
                Debugs.Repository.Exception(e);
            }
            return Task.CompletedTask;
        }
    }
}
