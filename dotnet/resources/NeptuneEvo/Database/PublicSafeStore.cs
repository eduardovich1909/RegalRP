using System;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    public enum SafeDialResult { Invalid,Next,Failed,Completed }
    public sealed class PublicSafeConfig
    {
        public int Id,Min,Max,Multiplier;
        public float Rotation;
        public string Pos,Address;
        public PublicSafeConfig Copy()=>(PublicSafeConfig)MemberwiseClone();
    }
    public sealed class SafeAttemptSnapshot
    {
        public PublicSafeConfig Config;
        public FuelAuthoritySnapshot Authority;
        public ItemsData Source;
        public bool Mask,Partner;
        public SafeAttemptSnapshot Copy()=>new SafeAttemptSnapshot{Config=Config.Copy(),Authority=FuelLimitIntent.Copy(Authority),
            Source=FactionResourceTransferStore.Copy(Source),Mask=Mask,Partner=Partner};
    }
    // Staged, one-use public game interaction. The server owns the angle,
    // source item and stage; the client merely reports its current UI angle.
    public sealed class SafeDialAttempt
    {
        private readonly object gate=new object();
        private readonly object player,account,character,session,member,faction,safe,shape;
        private readonly SafeAttemptSnapshot snapshot;
        private readonly int[] angles;
        private int stage;
        private Guid token=Guid.NewGuid();
        public Guid Operation{get;}=Guid.NewGuid();
        public DateTime Expires{get;}
        public SafeAttemptSnapshot Quote=>snapshot.Copy();
        public int Stage{get{lock(gate)return stage;}}
        public Guid Token{get{lock(gate)return token;}}
        public int Angle{get{lock(gate)return stage>=0&&stage<angles.Length?angles[stage]:-1;}}
        public bool Finished{get{lock(gate)return stage<0;}}
        private SafeDialAttempt(SafeAttemptSnapshot q,int[] angles,object p,object a,object c,object s,object m,object f,object target,object x,DateTime now)
        {
            snapshot=q.Copy();this.angles=angles.ToArray();player=p;account=a;character=c;session=s;member=m;faction=f;safe=target;shape=x;
            Expires=now.AddMinutes(5);stage=0;
        }
        public static SafeDialAttempt Issue(SafeAttemptSnapshot q,int[] angles,object p,object a,object c,object s,object m,object f,object target,object x,DateTime now)
            =>PublicSafeStore.Valid(q)&&angles!=null&&angles.Length==3&&angles.All(v=>v>=0&&v<=360)&&new[]{p,a,c,s,m,f,target,x}.All(v=>v!=null)?
                new SafeDialAttempt(q,angles,p,a,c,s,m,f,target,x,now):null;
        public bool Actor(object p,object a,object c,object s)=>ReferenceEquals(player,p)&&ReferenceEquals(account,a)&&ReferenceEquals(character,c)&&ReferenceEquals(session,s);
        internal bool Bound(SafeAttemptSnapshot q,object p,object a,object c,object s,object m,object f,object target,object x,DateTime now)
            =>now<Expires&&Actor(p,a,c,s)&&ReferenceEquals(member,m)&&ReferenceEquals(faction,f)&&ReferenceEquals(safe,target)&&ReferenceEquals(shape,x)&&PublicSafeStore.Same(snapshot,q);
        public bool Matches(SafeAttemptSnapshot q,object p,object a,object c,object s,object m,object f,object target,object x,DateTime now)
            =>!Finished&&Bound(q,p,a,c,s,m,f,target,x,now);
        public SafeDialResult Step(Guid submitted,int angle,DateTime now)
        {
            lock(gate)
            {
                if(stage<0||now>=Expires||submitted==Guid.Empty||submitted!=token)return SafeDialResult.Invalid;
                token=Guid.Empty;
                if(angle!=angles[stage]){stage=-1;return SafeDialResult.Failed;}
                if(++stage==angles.Length){stage=-1;return SafeDialResult.Completed;}
                token=Guid.NewGuid();return SafeDialResult.Next;
            }
        }
        public bool Cancel()
        {
            lock(gate){if(stage<0)return false;stage=-1;token=Guid.Empty;return true;}
        }
    }
    [Table("public_safe_attempts")]
    public sealed class SafeAttemptReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("safe_id")] public int SafeId{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("login"),NotNull] public string Login{get;set;}
        [Column("name"),NotNull] public string Name{get;set;}
        [Column("fraction_id")] public int FractionId{get;set;}
        [Column("config_hash"),NotNull] public string ConfigHash{get;set;}
        [Column("source_sql_id")] public int SourceSqlId{get;set;}
        [Column("source_before")] public int SourceBefore{get;set;}
        [Column("source_after")] public int SourceAfter{get;set;}
        [Column("source_data")] public string SourceData{get;set;}
        [Column("opened")] public bool Opened{get;set;}
        [Column("loot")] public int Loot{get;set;}
        [Column("remaining")] public int Remaining{get;set;}
        [Column("revision")] public ulong Revision{get;set;}
        [Column("open_until")] public DateTime OpenUntil{get;set;}
        [Column("closed")] public bool Closed{get;set;}
        [Column("scope_before"),NotNull] public string ScopeBefore{get;set;}
        [Column("scope_after"),NotNull] public string ScopeAfter{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public static class PublicSafeStore
    {
        public const short Lockpick=11;
        public const int Stack=10,DurationSeconds=10800;
        private static DateTime Stamp(DateTime t)=>new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerSecond);
        public static bool GangOrBiker(int id)=>id>=1&&id<=5||id==16;
        public static bool ValidConfig(PublicSafeConfig q)=>q!=null&&q.Id>0&&q.Min>0&&q.Max>=q.Min&&!float.IsNaN(q.Rotation)&&!float.IsInfinity(q.Rotation)&&
            !string.IsNullOrWhiteSpace(q.Pos)&&q.Pos.Length<=256&&q.Address!=null&&q.Address.Length<=256;
        public static bool TryRange(PublicSafeConfig q,out int min,out int max)
        {
            min=max=0;if(!ValidConfig(q)||q.Multiplier<=0)return false;
            long lo=(long)q.Min*q.Multiplier,hi=(long)q.Max*q.Multiplier;
            if(lo<=0||hi<lo||hi>int.MaxValue)return false;
            min=(int)lo;max=(int)hi;return true;
        }
        // Interim A1 legacy claim cap. A2 will persist this same opposite
        // delta with the bag grant; no invalid data can increase the counter.
        public static bool TryLootAmount(int remaining,int existing,out int amount,out int after)
        {
            amount=after=0;
            if(remaining<=0||existing<0||existing>=VirtualBagStore.MaximumValue)return false;
            amount=Math.Min(remaining,VirtualBagStore.MaximumValue-existing);
            after=existing+amount;return amount>0;
        }
        public static bool SameConfig(PublicSafeConfig a,PublicSafeConfig b)=>ValidConfig(a)&&ValidConfig(b)&&a.Id==b.Id&&a.Min==b.Min&&a.Max==b.Max&&
            a.Pos==b.Pos&&a.Rotation==b.Rotation&&a.Address==b.Address&&a.Multiplier==b.Multiplier;
        internal static bool MatchesRow(PublicSafeConfig q,Safes row)=>ValidConfig(q)&&row!=null&&row.Id==q.Id&&row.Minamount==q.Min&&row.Maxamount==q.Max&&
            row.Pos==q.Pos&&row.Rotation==q.Rotation&&row.Address==q.Address;
        public static string ConfigHash(PublicSafeConfig q)
        {
            if(!ValidConfig(q))return null;
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new{q.Id,q.Min,q.Max,q.Pos,q.Rotation,q.Address,q.Multiplier})))).Replace("-","").ToLowerInvariant();
        }
        public static bool Valid(SafeAttemptSnapshot q)=>q!=null&&TryRange(q.Config,out _,out _)&&FuelBudgetStore.ValidFactionAuthority(q.Authority)&&
            GangOrBiker(q.Authority.FractionId)&&q.Mask&&q.Partner&&q.Source!=null&&q.Source.AutoId>0&&q.Source.DataId=="char_"+q.Authority.Uuid&&
            q.Source.Location=="inventory"&&q.Source.SlotId>=0&&q.Source.SlotId<100&&q.Source.ItemId==Lockpick&&q.Source.ItemCount>0&&q.Source.ItemCount<=Stack&&(q.Source.ItemData?.Length??0)<=46;
        public static bool Same(SafeAttemptSnapshot a,SafeAttemptSnapshot b)=>Valid(a)&&Valid(b)&&SameConfig(a.Config,b.Config)&&
            FuelBudgetStore.SameFactionAuthority(a.Authority,b.Authority)&&FactionResourceTransferStore.Equal(a.Source,b.Source);
        public static bool ValidScope(SafeAttemptSnapshot q,IReadOnlyList<ItemsData> scope)=>Valid(q)&&FactionResourceTransferStore.ValidScopeFor(q.Authority.Uuid,scope)&&
            scope.Any(x=>FactionResourceTransferStore.Equal(x,q.Source));
        internal static ItemsData[] ReadScope(ServerBD db,int actor,bool locked)
        {
            var variants=Enumerable.Range(0,16).Select(mask=>
            {
                string prefix=new string("char".Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray());
                return new DataParameter("o"+mask,prefix+"_"+actor);
            }).ToArray();
            return db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",variants.Select(x=>"@"+x.Name))+")"+(locked?" FOR UPDATE":""),variants).ToArray();
        }
        internal static Safes LockConfig(ServerBD db,int id)=>db.Query<Safes>("SELECT * FROM safes WHERE id=@id FOR UPDATE",new DataParameter("id",id)).SingleOrDefault();
        public static bool HasPending(ServerBD db,int actor,int safeId)=>db==null||
            db.GetTable<SafeAttemptReceipt>().Any(x=>!x.Published&&(actor>0&&x.Actor==actor||safeId>0&&x.SafeId==safeId))||
            PublicSafeLootStore.HasPending(db,actor,safeId);
        public static bool CreateConfig(ServerBD db,PublicSafeConfig q)
        {
            if(db==null||!ValidConfig(q))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            if(LockConfig(db,q.Id)!=null||HasPending(db,0,q.Id))return false;
            if(db.Execute("INSERT INTO safes(id,minamount,maxamount,pos,rotation,address) VALUES(@id,@min,@max,@pos,@rot,@address)",
                new DataParameter("id",q.Id),new DataParameter("min",q.Min),new DataParameter("max",q.Max),new DataParameter("pos",q.Pos),
                new DataParameter("rot",q.Rotation),new DataParameter("address",q.Address))!=1||!MatchesRow(q,LockConfig(db,q.Id)))return false;
            tx.Commit();return true;
        }
        public static bool RemoveConfig(ServerBD db,PublicSafeConfig q)
        {
            if(db==null||!ValidConfig(q))return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            if(!MatchesRow(q,LockConfig(db,q.Id))||HasPending(db,0,q.Id))return false;
            var active=LockActiveRound(db,q.Id);
            if(active.Length>1||active.Length==1&&!CloseLocked(db,active[0]))return false;
            if(db.Safes.Where(x=>x.Id==q.Id).Delete()!=1)return false;
            tx.Commit();return true;
        }
        // Both successful and failed completed attempts consume exactly one
        // server-owned lockpick. No generic inventory conservation relaxation.
        public static SafeAttemptReceipt Settle(ServerBD db,SafeAttemptSnapshot q,Guid operation,IReadOnlyList<ItemsData> scope,bool opened,int loot,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!ValidScope(q,scope)||!TryRange(q.Config,out int min,out int max)||
                (opened?loot<min||(min==max?loot!=min:loot>=max):loot!=0))return null;
            string token=operation.ToString("N");int actor=q.Authority.Uuid,id=q.Config.Id;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(!FuelBudgetStore.LockFactionAuthority(db,q.Authority)||!MatchesRow(q.Config,LockConfig(db,id)))return null;
            if(db.Query<SafeAttemptReceipt>("SELECT * FROM public_safe_attempts WHERE operation=@op OR (published=0 AND (actor=@actor OR safe_id=@safe)) OR (safe_id=@safe AND opened=1 AND closed=0) FOR UPDATE",
                new DataParameter("op",token),new DataParameter("actor",actor),new DataParameter("safe",id)).Any()||
                db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==actor||x.Second==actor))||
                VirtualBagStore.HasPending(db,actor)||VirtualBagStore.HasConflictingPending(db,actor)||
                !FactionResourceTransferStore.EqualScope(scope,ReadScope(db,actor,true)))return null;
            int old=q.Source.ItemCount.Value,left=old-1;
            var source=db.ItemsData.Where(x=>x.AutoId==q.Source.AutoId&&x.DataId==q.Source.DataId&&x.Location=="inventory"&&x.SlotId==q.Source.SlotId&&
                x.ItemId==Lockpick&&x.ItemCount==old&&x.ItemData==q.Source.ItemData);
            if(left==0)db.Notes.Where(x=>x.ItemId==q.Source.AutoId).Delete();
            if((left==0?source.Delete():source.Set(x=>x.ItemCount,left).Update())!=1)throw new InvalidOperationException("Public safe exact lockpick changed.");
            var after=scope.Where(x=>x.AutoId!=q.Source.AutoId).Select(FactionResourceTransferStore.Copy).ToList();
            if(left>0){var remaining=FactionResourceTransferStore.Copy(q.Source);remaining.ItemCount=left;after.Add(remaining);}
            var r=new SafeAttemptReceipt{Operation=token,SafeId=id,Actor=actor,Login=q.Authority.Login,Name=q.Authority.Name,FractionId=q.Authority.FractionId,
                ConfigHash=ConfigHash(q.Config),SourceSqlId=q.Source.AutoId,SourceBefore=old,SourceAfter=left,SourceData=q.Source.ItemData,
                Opened=opened,Loot=loot,Remaining=loot,Revision=0,OpenUntil=Stamp(opened?now.AddSeconds(DurationSeconds):now),Closed=!opened,
                ScopeBefore=FactionResourceTransferStore.ScopeHash(scope),ScopeAfter=FactionResourceTransferStore.ScopeHash(after),Published=false,Created=Stamp(now)};
            if(db.Insert(r)!=1)throw new InvalidOperationException("Public safe receipt failed.");
            tx.Commit();return r;
        }
        public static bool MarkPublished(ServerBD db,SafeAttemptReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<SafeAttemptReceipt>()
            .Where(x=>x.Operation==r.Operation&&x.SafeId==r.SafeId&&x.Actor==r.Actor&&x.Login==r.Login&&x.Name==r.Name&&x.FractionId==r.FractionId&&
                x.ConfigHash==r.ConfigHash&&x.SourceSqlId==r.SourceSqlId&&x.SourceBefore==r.SourceBefore&&x.SourceAfter==r.SourceAfter&&x.SourceData==r.SourceData&&
                x.Opened==r.Opened&&x.Loot==r.Loot&&x.Remaining==r.Remaining&&x.Revision==r.Revision&&x.OpenUntil==r.OpenUntil&&x.Closed==r.Closed&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&
                x.Created==r.Created&&!x.Published).Set(x=>x.Published,true).Update()==1;
        internal static SafeAttemptReceipt[] LockActiveRound(ServerBD db,int id)
            =>db.Query<SafeAttemptReceipt>("SELECT * FROM public_safe_attempts WHERE safe_id=@id AND opened=1 AND closed=0 FOR UPDATE",new DataParameter("id",id)).ToArray();
        internal static bool SameActiveRound(SafeAttemptReceipt a,SafeAttemptReceipt b)=>a!=null&&b!=null&&a.Opened&&b.Opened&&!a.Closed&&!b.Closed&&
            a.SafeId==b.SafeId&&a.Operation==b.Operation&&a.ConfigHash==b.ConfigHash&&a.Loot==b.Loot&&a.OpenUntil==b.OpenUntil&&a.Created==b.Created&&
            a.Remaining==b.Remaining&&a.Revision==b.Revision;
        private static bool CloseLocked(ServerBD db,SafeAttemptReceipt expected)
        {
            if(expected==null||!expected.Published||!expected.Opened||expected.Closed||expected.Remaining<0||expected.Remaining>expected.Loot||expected.Revision==ulong.MaxValue||expected.Revision>(ulong)(expected.Loot-expected.Remaining))return false;
            return db.GetTable<SafeAttemptReceipt>().Where(x=>x.SafeId==expected.SafeId&&x.Operation==expected.Operation&&x.Opened&&x.Published&&!x.Closed&&
                    x.ConfigHash==expected.ConfigHash&&x.Loot==expected.Loot&&x.OpenUntil==expected.OpenUntil&&x.Remaining==expected.Remaining&&x.Revision==expected.Revision)
                .Set(x=>x.Closed,true).Set(x=>x.Remaining,0).Set(x=>x.Revision,expected.Revision+1).Update()==1;
        }
        public static bool CloseRound(ServerBD db,SafeAttemptReceipt expected,DateTime now,bool restart=false)
        {
            if(db==null||expected==null||expected.SafeId<=0||!Guid.TryParseExact(expected.Operation,"N",out _)||!restart&&expected.OpenUntil>now)return false;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
            if(LockConfig(db,expected.SafeId)==null||HasPending(db,0,expected.SafeId))return false;
            var active=LockActiveRound(db,expected.SafeId);
            if(active.Length!=1||!SameActiveRound(expected,active[0])||!CloseLocked(db,active[0]))return false;
            tx.Commit();return true;
        }
        public static bool Reconcile(ServerBD db,SafeAttemptReceipt r)
        {
            if(db==null||r==null||r.Published||r.Actor<=0||r.SourceSqlId<=0||r.SourceBefore<=0||r.SourceAfter!=r.SourceBefore-1)return false;
            var a=db.Accounts.SingleOrDefault(x=>x.Login==r.Login);
            var c=db.Characters.SingleOrDefault(x=>x.Uuid==r.Actor&&!x.IsDelete);
            if(a==null||a.Login!=r.Login||!CompensationStore.Owns(a,r.Actor)||c==null||c.Firstname+"_"+c.Lastname!=r.Name)return false;
            var scope=ReadScope(db,r.Actor,false);
            if(FactionResourceTransferStore.ScopeHash(scope)!=r.ScopeAfter)return false;
            var source=db.ItemsData.SingleOrDefault(x=>x.AutoId==r.SourceSqlId);
            return r.SourceAfter==0?source==null:source!=null&&source.DataId=="char_"+r.Actor&&source.Location=="inventory"&&source.ItemId==Lockpick&&
                source.ItemCount==r.SourceAfter&&source.ItemData==r.SourceData;
        }
    }
}
