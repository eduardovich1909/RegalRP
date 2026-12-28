using System;
using System.Linq;
using global::Database;
using LinqToDB;
using LinqToDB.Data;

namespace NeptuneEvo.Database
{
    // Fracranks has no unique key in the legacy schema. All membership
    // writes lock the character first and prove exact cardinality/name.
    public static class FractionMembershipStore
    {
        public static bool Same(Fracranks a,Fracranks b)=>a!=null&&b!=null&&a.Uuid==b.Uuid&&a.Name==b.Name&&
            a.Id==b.Id&&a.Rank==b.Rank&&a.Date==b.Date&&a.Avatar==b.Avatar&&a.DepartmentId==b.DepartmentId&&
            a.DepartmentRank==b.DepartmentRank&&a.Access==b.Access&&a.@lock==b.@lock&&a.Score==b.Score&&
            a.LastLoginDate==b.LastLoginDate&&a.Time==b.Time&&a.Tasks==b.Tasks;

        public static Fracranks[] Read(ServerBD db,int uuid,string name)=>
            db.Fracranks.Where(r=>r.Uuid==uuid||r.Name==name).ToArray();

        private static bool Valid(Fracranks r,int uuid,string name)=>r!=null&&uuid>0&&r.Uuid==uuid&&
            !string.IsNullOrWhiteSpace(name)&&r.Name==name&&r.Id>0&&r.Rank>=0&&r.Rank<=byte.MaxValue;

        private static bool LockCharacter(ServerBD db,int uuid,string name)
        {
            var q=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete);
            if(q.Set(c=>c.Onduty,c=>c.Onduty).Update()!=1)return false;
            var c=q.Single();
            return c.Firstname+"_"+c.Lastname==name;
        }

        private static void LockFaction(ServerBD db,int id)=>
            db.Execute("INSERT INTO purchase_identifier_locks(kind,`value`) VALUES ('fraction',@v) ON DUPLICATE KEY UPDATE `value`=`value`",new DataParameter("v",id.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // Called with the exact character already locked in the outer reset.
        internal static bool LockExact(ServerBD db,int uuid,string name,Fracranks expected,bool ordinaryOnly)
        {
            if(expected==null)return Read(db,uuid,name).Length==0;
            if(!Valid(expected,uuid,name))return false;
            LockFaction(db,expected.Id);
            var all=db.Fracranks.Where(r=>r.Uuid==uuid||r.Name==name);
            if(all.Set(r=>r.Rank,r=>r.Rank).Update()!=1||!Same(all.Single(),expected))return false;
            if(ordinaryOnly)
            {
                var ranks=db.Fractionranks.Where(r=>r.Fraction==expected.Id).Select(r=>r.Rank).ToArray();
                if(ranks.Length==0||ranks.Any(r=>!r.HasValue)||ranks.Distinct().Count()!=ranks.Length||
                    !ranks.Contains(expected.Rank)||expected.Rank>=ranks.Max())return false;
            }
            return true;
        }

        internal static bool DeleteLocked(ServerBD db,Fracranks expected)=>
            expected==null||db.Fracranks.Where(r=>r.Uuid==expected.Uuid&&r.Id==expected.Id&&r.Name==expected.Name).Delete()==1;

        public static bool Add(ServerBD db,Fracranks row)
        {
            if(row==null||!Valid(row,row.Uuid,row.Name))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockCharacter(db,row.Uuid,row.Name))return false;
            LockFaction(db,row.Id);
            if(!LockExact(db,row.Uuid,row.Name,null,false))return false;
            if(db.Insert(row)!=1||db.Characters.Where(c=>c.Uuid==row.Uuid).Set(c=>c.Onduty,"").Update()!=1)
                throw new InvalidOperationException("Faction membership insert failed.");
            tx.Commit();return true;
        }

        public static bool Remove(ServerBD db,Fracranks expected)
        {
            if(expected==null)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockCharacter(db,expected.Uuid,expected.Name)||!LockExact(db,expected.Uuid,expected.Name,expected,false))return false;
            if(!DeleteLocked(db,expected)||db.Characters.Where(c=>c.Uuid==expected.Uuid).Set(c=>c.Onduty,"").Update()!=1)
                throw new InvalidOperationException("Faction membership delete failed.");
            tx.Commit();return true;
        }

        public static bool Save(ServerBD db,Fracranks expected,Fracranks next)
        {
            if(expected==null||next==null||!Valid(next,expected.Uuid,expected.Name)||next.Id!=expected.Id||next.Date!=expected.Date)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockCharacter(db,expected.Uuid,expected.Name)||!LockExact(db,expected.Uuid,expected.Name,expected,false))return false;
            if(db.Fracranks.Where(r=>r.Uuid==expected.Uuid&&r.Id==expected.Id&&r.Name==expected.Name)
                .Set(r=>r.Rank,next.Rank).Set(r=>r.Avatar,next.Avatar).Set(r=>r.DepartmentId,next.DepartmentId)
                .Set(r=>r.DepartmentRank,next.DepartmentRank).Set(r=>r.Access,next.Access).Set(r=>r.@lock,next.@lock)
                .Set(r=>r.Score,next.Score).Set(r=>r.LastLoginDate,next.LastLoginDate).Set(r=>r.Time,next.Time).Set(r=>r.Tasks,next.Tasks).Update()!=1)
                throw new InvalidOperationException("Faction membership update failed.");
            tx.Commit();return true;
        }

        public static bool MigrateLegacy(ServerBD db,int uuid,string name,int id,int rank,DateTime now)
        {
            if(id<=0||rank<0||rank>byte.MaxValue)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!LockCharacter(db,uuid,name))return false;
            LockFaction(db,id);
            var character=db.Characters.Single(c=>c.Uuid==uuid);
            if(character.Fraction!=id||character.Fractionlvl!=rank)return false;
            var rows=Read(db,uuid,name);
            if(rows.Length>1)return false;
            if(rows.Length==1)
            {
                if(!Valid(rows[0],uuid,name)||rows[0].Id!=id||rows[0].Rank!=rank||
                    !LockExact(db,uuid,name,rows[0],false))return false;
            }
            else if(db.Insert(new Fracranks{Uuid=uuid,Name=name,Id=id,Rank=rank,Avatar="",Access="[]",@lock="[]",
                Date=now,LastLoginDate=now,Time="{}",Tasks="[]"})!=1)
                throw new InvalidOperationException("Legacy faction insert failed.");
            if(db.Characters.Where(c=>c.Uuid==uuid).Set(c=>c.Fraction,0).Set(c=>c.Fractionlvl,0).Update()!=1)
                throw new InvalidOperationException("Legacy faction flag clear failed.");
            tx.Commit();return true;
        }

        // Explicit whole-faction admin clear, not part of player confiscation.
        public static bool ClearFaction(ServerBD db,int id,Fracranks[] expected)
        {
            if(id<=0||expected==null||expected.Any(r=>r==null||r.Id!=id)||
                expected.Select(r=>r.Uuid).Distinct().Count()!=expected.Length)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            foreach(var r in expected.OrderBy(r=>r.Uuid))
                if(!LockCharacter(db,r.Uuid,r.Name))return false;
            LockFaction(db,id);
            var actual=db.Fracranks.Where(r=>r.Id==id).ToArray();
            if(actual.Length!=expected.Length||!actual.OrderBy(r=>r.Uuid).Zip(expected.OrderBy(r=>r.Uuid),Same).All(x=>x))return false;
            foreach(var r in expected.OrderBy(r=>r.Uuid))
                if(!LockExact(db,r.Uuid,r.Name,r,false))return false;
            foreach(var r in expected.OrderBy(r=>r.Uuid))
                if(!DeleteLocked(db,r)||db.Characters.Where(c=>c.Uuid==r.Uuid).Set(c=>c.Onduty,"").Update()!=1)
                    throw new InvalidOperationException("Whole faction membership clear failed.");
            tx.Commit();return true;
        }
    }
}
