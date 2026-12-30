using System;
using System.Linq;
using System.Collections.Generic;
using global::Database;
using LinqToDB;
using LinqToDB.Data;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
    // Public ordinary inventory/backpack drops only. Owner-locked props, robbery bags,
    // equipped items and virtual/synthetic grants require their own lifecycle.
    public readonly struct GroundPosition
    {
        public readonly double X,Y,Z,Rx,Ry,Rz;
        public readonly uint Dimension;
        public GroundPosition(double x,double y,double z,double rx,double ry,double rz,uint dimension)
        {X=x;Y=y;Z=z;Rx=rx;Ry=ry;Rz=rz;Dimension=dimension;}
        private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x)&&Math.Abs(x)<=100000;
        public bool Valid=>Finite(X)&&Finite(Y)&&Finite(Z)&&Finite(Rx)&&Finite(Ry)&&Finite(Rz);
        public bool Near(GroundPosition other,double radius)=>Valid&&other.Valid&&Dimension==other.Dimension&&
            (X-other.X)*(X-other.X)+(Y-other.Y)*(Y-other.Y)+(Z-other.Z)*(Z-other.Z)<radius*radius;
    }
    [Table("ground_drops")]
    public sealed class GroundDropRow
    {
        [Column("id"),PrimaryKey,NotNull] public string Id{get;set;}
        [Column("item_sql_id")] public int ItemSqlId{get;set;}
        [Column("creator")] public int Creator{get;set;}
        [Column("x")] public double X{get;set;}
        [Column("y")] public double Y{get;set;}
        [Column("z")] public double Z{get;set;}
        [Column("rx")] public double Rx{get;set;}
        [Column("ry")] public double Ry{get;set;}
        [Column("rz")] public double Rz{get;set;}
        [Column("dimension")] public uint Dimension{get;set;}
        [Column("expires")] public DateTime Expires{get;set;}
        public GroundPosition Position=>new GroundPosition(X,Y,Z,Rx,Ry,Rz,Dimension);
    }
    [Table("ground_drop_receipts")]
    public sealed class GroundDropReceipt
    {
        [Column("operation"),PrimaryKey,NotNull] public string Operation{get;set;}
        [Column("drop_id"),NotNull] public string DropId{get;set;}
        [Column("actor")] public int Actor{get;set;}
        [Column("direction")] public int Direction{get;set;} // 1 drop,2 pickup,3 expiry/removal
        [Column("item_sql_id")] public int ItemSqlId{get;set;}
        [Column("item_id")] public short ItemId{get;set;}
        [Column("item_data")] public string ItemData{get;set;}
        [Column("amount")] public int Amount{get;set;}
        [Column("remaining")] public int Remaining{get;set;}
        [Column("actor_hash")] public string ActorHash{get;set;}
        [Column("backpack_bag_id")] public int BackpackBagId{get;set;}
        [Column("backpack_owner")] public string BackpackOwner{get;set;}
        [Column("backpack_capacity")] public int BackpackCapacity{get;set;}
        [Column("backpack_before_hash")] public string BackpackBeforeHash{get;set;}
        [Column("backpack_after_hash")] public string BackpackAfterHash{get;set;}
        [Column("published")] public bool Published{get;set;}
        [Column("created")] public DateTime Created{get;set;}
    }
    public sealed class GroundDropResult
    {
        public GroundDropReceipt Receipt;
        public GroundDropRow Ground;
        public ItemsData Item;
        public IReadOnlyList<InventorySlotChange> Changes;
        public IReadOnlyList<ItemsData> ActorAfter;
        public IReadOnlyList<ItemsData> BackpackAfter;
    }
    public static class GroundDropStore
    {
        public const int Capacity=100;
        private static bool Token(string id)=>Guid.TryParseExact(id,"N",out var g)&&g!=Guid.Empty&&id==g.ToString("N");
        // Base64url of the full 128-bit token, case-sensitive and <=32 chars.
        public static string Owner(string id)=>Token(id)?"ground_"+Convert.ToBase64String(Guid.ParseExact(id,"N").ToByteArray()).TrimEnd('=').Replace('+','-').Replace('/','_'):null;
        private static DateTime Stamp(DateTime t)=>new DateTime(t.Ticks-t.Ticks%TimeSpan.TicksPerSecond);
        public static bool Valid(GroundDropRow d,ItemsData item)=>d!=null&&Token(d.Id)&&d.Creator>0&&d.ItemSqlId>0&&d.Position.Valid&&
            item!=null&&item.AutoId==d.ItemSqlId&&item.DataId==Owner(d.Id)&&item.Location=="drop"&&item.SlotId==0&&item.ItemId.HasValue&&item.ItemId!=0&&item.ItemCount>0&&(item.ItemData?.Length??0)<=46;
        public static bool CanPickup(GroundDropRow d,GroundPosition actor,DateTime now)=>d!=null&&now<d.Expires&&d.Position.Near(actor,5);
        public static bool Same(GroundDropRow a,GroundDropRow b)=>a!=null&&b!=null&&a.Id==b.Id&&a.ItemSqlId==b.ItemSqlId&&a.Creator==b.Creator&&
            a.X==b.X&&a.Y==b.Y&&a.Z==b.Z&&a.Rx==b.Rx&&a.Ry==b.Ry&&a.Rz==b.Rz&&a.Dimension==b.Dimension&&a.Expires==b.Expires;
        private static ItemsData Copy(ItemsData x)=>FactionResourceTransferStore.Copy(x);
        private static bool Scope(int actor,IReadOnlyList<ItemsData> rows)=>FactionResourceTransferStore.ValidScopeFor(actor,rows);
        public const short OrdinaryBackpack=-5;
        public static string BackpackOwner(int bagId)=>bagId>0?"backpack_"+bagId:null;
        public static bool ValidBackpackScope(int bagId,int capacity,IReadOnlyList<ItemsData> rows)
        {
            string owner=BackpackOwner(bagId);
            return owner!=null&&capacity>0&&capacity<=32768&&rows!=null&&rows.Count<=capacity&&
                rows.All(x=>x!=null&&x.AutoId>0&&x.DataId==owner&&x.Location=="backpack"&&x.SlotId.HasValue&&x.SlotId>=0&&x.SlotId<capacity&&
                    x.ItemId.HasValue&&x.ItemId!=0&&x.ItemCount>0&&(x.ItemData?.Length??0)<=46)&&
                rows.Select(x=>x.AutoId).Distinct().Count()==rows.Count&&rows.Select(x=>x.SlotId).Distinct().Count()==rows.Count;
        }
        public static bool ValidBackpackBinding(int actor,ItemsData bag,IReadOnlyList<ItemsData> actorRows,int capacity,IReadOnlyList<ItemsData> backpackRows)
            =>Scope(actor,actorRows)&&bag!=null&&bag.AutoId>0&&bag.DataId=="char_"+actor&&bag.Location=="accessories"&&bag.SlotId==8&&
                bag.ItemId==OrdinaryBackpack&&bag.ItemCount==1&&actorRows.Any(x=>FactionResourceTransferStore.Equal(x,bag))&&
                ValidBackpackScope(bag.AutoId,capacity,backpackRows)&&!actorRows.Select(x=>x.AutoId).Intersect(backpackRows.Select(x=>x.AutoId)).Any();
        internal static string[] OwnerVariants(string owner)
        {
            if(string.IsNullOrEmpty(owner))return Array.Empty<string>();
            string kind=owner.StartsWith("char_",StringComparison.Ordinal)?"char":owner.StartsWith("backpack_",StringComparison.Ordinal)?"backpack":null;
            return kind==null?new[]{owner}:Enumerable.Range(0,1<<kind.Length).Select(mask=>
                new string(kind.Select((ch,i)=>(mask&(1<<i))==0?ch:char.ToUpperInvariant(ch)).ToArray())+owner.Substring(kind.Length)).ToArray();
        }
        // Exact two-owner pending scope used while the shared queue gate
        // is held. A row already moved between these two scopes may appear
        // under its previous persisted owner, so captured IDs are compared
        // globally; the actual queued row is checked again by Items.
        public static bool PendingBackpackScopesSafe(int actor,int bagId,IEnumerable<int> captured,IEnumerable<int> persistedActor,
            IEnumerable<int> persistedBackpack,IEnumerable<(int Id,string Owner)> pending)
        {
            if(actor<=0||bagId<=0||captured==null||persistedActor==null||persistedBackpack==null||pending==null)return false;
            var ids=captured.ToArray();var exact=ids.ToHashSet();
            if(ids.Any(x=>x<=0)||exact.Count!=ids.Length)return false;
            var previous=persistedActor.Concat(persistedBackpack).ToHashSet();
            var owners=OwnerVariants("char_"+actor).Concat(OwnerVariants(BackpackOwner(bagId))).ToHashSet(StringComparer.Ordinal);
            return !pending.Any(x=>!exact.Contains(x.Id)&&(previous.Contains(x.Id)||x.Owner!=null&&owners.Contains(x.Owner)));
        }
        private static ItemsData[] ScopeRows(ServerBD db,string owner,bool locked)
        {
            // Binary indexed owner lookup; reject casing aliases without
            // locking/scanning the whole items table. Backpack prefix has
            // 8 letters (256 variants), and the exact numeric bag ID is fixed.
            var variants=OwnerVariants(owner).Select((value,i)=>new DataParameter("o"+i,value)).ToArray();
            if(variants.Length==0)return Array.Empty<ItemsData>();
            return db.Query<ItemsData>("SELECT * FROM items_data WHERE data_id IN ("+string.Join(",",variants.Select(x=>"@"+x.Name))+")"+(locked?" FOR UPDATE":""),variants).ToArray();
        }
        private static ItemsData[] LockedScope(ServerBD db,string owner)=>ScopeRows(db,owner,true);
        private static GroundDropRow LockedGround(ServerBD db,string id)
            =>db.Query<GroundDropRow>("SELECT * FROM ground_drops WHERE id=@id FOR UPDATE",new DataParameter("id",id)).SingleOrDefault();
        public static bool HasPending(ServerBD db,int actor,string id,int backpackBagId=0)=>db.GetTable<GroundDropReceipt>()
            .Any(r=>!r.Published&&(actor>0&&r.Actor==actor||r.DropId==id||backpackBagId>0&&r.BackpackBagId==backpackBagId));
        private static bool LockActor(ServerBD db,int actor,string login,string name,IReadOnlyList<ItemsData> scope)
        {
            if(actor<=0||string.IsNullOrWhiteSpace(login)||string.IsNullOrWhiteSpace(name)||!Scope(actor,scope))return false;
            var accounts=db.Query<global::Database.Accounts>("SELECT * FROM accounts WHERE login=@login FOR UPDATE",new DataParameter("login",login)).ToArray();
            if(accounts.Length!=1||accounts[0].Login!=login||!CompensationStore.Owns(accounts[0],actor))return false;
            var chars=db.Query<Characters>("SELECT * FROM characters WHERE uuid=@id FOR UPDATE",new DataParameter("id",actor)).ToArray();
            return chars.Length==1&&!chars[0].IsDelete&&chars[0].Firstname+"_"+chars[0].Lastname==name&&(chars[0].Demorgan??0)<=0&&
                !db.Query<InventoryTradeRow>("SELECT * FROM inventory_trades WHERE state=0 AND (first_uuid=@id OR second_uuid=@id) FOR UPDATE",new DataParameter("id",actor)).Any()&&
                FactionResourceTransferStore.EqualScope(scope,LockedScope(db,"char_"+actor));
        }
        private static bool OperationAvailable(ServerBD db,string operation,int actor,string id,int bagId=0)
            =>!db.Query<GroundDropReceipt>("SELECT * FROM ground_drop_receipts WHERE operation=@op OR (published=0 AND (drop_id=@id OR actor=@actor OR (@bag>0 AND backpack_bag_id=@bag))) FOR UPDATE",
                new DataParameter("op",operation),new DataParameter("id",id),new DataParameter("actor",actor),new DataParameter("bag",bagId)).Any()&&
                !VirtualBagStore.HasPending(db,actor)&&!PublicSafeStore.HasPending(db,actor,0);
        private static ItemsData[] ActorAfter(string owner,IReadOnlyList<ItemsData> scope,IReadOnlyList<InventorySlotChange> changes)
        {
            var ids=changes.Where(c=>c.Before?.DataId==owner).Select(c=>c.Before.AutoId).ToHashSet();
            return scope.Where(x=>!ids.Contains(x.AutoId)).Concat(changes.Where(c=>c.After?.DataId==owner).Select(c=>c.After)).Select(Copy).ToArray();
        }
        private static GroundDropReceipt Receipt(string op,string id,int actor,int direction,ItemsData item,int amount,int remaining,ItemsData[] after,DateTime now)
            =>new GroundDropReceipt{Operation=op,DropId=id,Actor=actor,Direction=direction,ItemSqlId=item.AutoId,ItemId=item.ItemId.Value,ItemData=item.ItemData??"",
                Amount=amount,Remaining=remaining,ActorHash=FactionResourceTransferStore.ScopeHash(after),Published=false,Created=Stamp(now)};
        public static GroundDropResult Drop(ServerBD db,int actor,string login,string name,Guid operation,ItemsData source,int amount,
            IReadOnlyList<ItemsData> scope,GroundPosition position,GroundPosition actorPosition,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!Scope(actor,scope)||source==null||source.DataId!="char_"+actor||source.Location!="inventory"||
                !scope.Any(x=>FactionResourceTransferStore.Equal(x,source))||amount<=0||amount>source.ItemCount||!position.Near(actorPosition,8))return null;
            string id=operation.ToString("N"),owner=Owner(id),charOwner=source.DataId;
            var remaining=amount==source.ItemCount?null:Copy(source);if(remaining!=null)remaining.ItemCount-=amount;
            var ground=new ItemsData{AutoId=remaining==null?source.AutoId:0,DataId=owner,Location="drop",SlotId=0,ItemId=source.ItemId,ItemCount=amount,ItemData=source.ItemData};
            var changes=new[]{new InventorySlotChange{Before=Copy(source),After=remaining},new InventorySlotChange{After=ground}};
            var d=new GroundDropRow{Id=id,Creator=actor,X=position.X,Y=position.Y,Z=position.Z,Rx=position.Rx,Ry=position.Ry,Rz=position.Rz,Dimension=position.Dimension,Expires=Stamp(now.AddMinutes(360))};
            GroundDropReceipt receipt=null;ItemsData[] after=null;
            bool ok=InventoryBatchStore.Apply(db,changes,preflight:()=>LockActor(db,actor,login,name,scope)&&OperationAvailable(db,id,actor,id)&&
                LockedGround(db,id)==null&&LockedScope(db,owner).Length==0,sideEffect:()=>
            {
                d.ItemSqlId=ground.AutoId;after=ActorAfter(charOwner,scope,changes);
                receipt=Receipt(id,id,actor,1,ground,amount,amount,after,now);
                return db.Insert(d)==1&&db.Insert(receipt)==1;
            });
            return ok?new GroundDropResult{Receipt=receipt,Ground=d,Item=Copy(ground),Changes=changes,ActorAfter=after}:null;
        }
        // Separate source scope: the actual equipped ordinary bag SQL ID
        // owns this backpack. The generic conserved move is unchanged.
        public static GroundDropResult DropBackpack(ServerBD db,int actor,string login,string name,Guid operation,ItemsData equippedBag,
            IReadOnlyList<ItemsData> actorScope,int capacity,IReadOnlyList<ItemsData> backpackScope,ItemsData source,int amount,int stackLimit,
            GroundPosition position,GroundPosition actorPosition,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!ValidBackpackBinding(actor,equippedBag,actorScope,capacity,backpackScope)||
                source==null||source.DataId!=BackpackOwner(equippedBag.AutoId)||source.Location!="backpack"||
                source.ItemId<=0||source.ItemId==2||source.ItemId==12||source.ItemId==15||source.ItemId==19||source.ItemId==41||
                !backpackScope.Any(x=>FactionResourceTransferStore.Equal(x,source))||amount<=0||amount>source.ItemCount||
                stackLimit<=1||source.ItemCount>stackLimit||!position.Near(actorPosition,8))return null;
            string id=operation.ToString("N"),owner=Owner(id),backpackOwner=source.DataId;
            var remaining=amount==source.ItemCount?null:Copy(source);if(remaining!=null)remaining.ItemCount-=amount;
            var ground=new ItemsData{AutoId=remaining==null?source.AutoId:0,DataId=owner,Location="drop",SlotId=0,ItemId=source.ItemId,ItemCount=amount,ItemData=source.ItemData};
            var changes=new[]{new InventorySlotChange{Before=Copy(source),After=remaining},new InventorySlotChange{After=ground}};
            var d=new GroundDropRow{Id=id,Creator=actor,X=position.X,Y=position.Y,Z=position.Z,Rx=position.Rx,Ry=position.Ry,Rz=position.Rz,Dimension=position.Dimension,Expires=Stamp(now.AddMinutes(360))};
            GroundDropReceipt receipt=null;ItemsData[] after=null;
            var actorAfter=actorScope.Select(Copy).ToArray();
            bool ok=InventoryBatchStore.Apply(db,changes,preflight:()=>LockActor(db,actor,login,name,actorScope)&&
                OperationAvailable(db,id,actor,id,equippedBag.AutoId)&&
                FactionResourceTransferStore.EqualScope(backpackScope,LockedScope(db,backpackOwner))&&
                LockedGround(db,id)==null&&LockedScope(db,owner).Length==0,sideEffect:()=>
            {
                d.ItemSqlId=ground.AutoId;after=ActorAfter(backpackOwner,backpackScope,changes);
                receipt=Receipt(id,id,actor,1,ground,amount,amount,actorAfter,now);
                receipt.BackpackBagId=equippedBag.AutoId;receipt.BackpackOwner=backpackOwner;receipt.BackpackCapacity=capacity;
                receipt.BackpackBeforeHash=FactionResourceTransferStore.ScopeHash(backpackScope);receipt.BackpackAfterHash=FactionResourceTransferStore.ScopeHash(after);
                return db.Insert(d)==1&&db.Insert(receipt)==1;
            });
            return ok?new GroundDropResult{Receipt=receipt,Ground=d,Item=Copy(ground),Changes=changes,ActorAfter=actorAfter,BackpackAfter=after}:null;
        }
        public static bool TryPickupPlan(int actor,IReadOnlyList<ItemsData> scope,ItemsData item,int stack,int carryLimit,out InventorySlotChange[] changes)
        {
            changes=null;
            if(!Scope(actor,scope)||item==null||item.AutoId<=0||item.ItemCount<=0||item.ItemId==null||item.ItemId==0||stack<=0||carryLimit<stack||item.ItemCount>stack||scope.Any(x=>x.ItemId==item.ItemId&&x.ItemCount>stack))return false;
            // Count every owned non-trade location, as isFreeSlots does.
            long total=scope.Where(x=>x.Location!="trade"&&x.ItemId==item.ItemId).Sum(x=>(long)x.ItemCount.Value);
            long desired=Math.Min(item.ItemCount.Value,carryLimit-total);if(desired<=0)return false;
            string owner="char_"+actor;
            var rows=scope.Where(x=>x.Location=="inventory").ToDictionary(x=>x.SlotId.Value);
            var compatible=stack>1?rows.Values.Where(x=>x.ItemId==item.ItemId&&(x.ItemData??"")== (item.ItemData??"")&&x.ItemCount<stack).OrderBy(x=>x.SlotId).ToArray():Array.Empty<ItemsData>();
            var empty=Enumerable.Range(0,Capacity).Select(x=>(short)x).Where(x=>!rows.ContainsKey(x)).ToArray();
            long possible=compatible.Sum(x=>(long)stack-x.ItemCount.Value)+(long)stack*empty.Length;
            int count=(int)Math.Min(desired,possible);if(count<=0)return false;
            var nextGround=count==item.ItemCount?null:Copy(item);if(nextGround!=null)nextGround.ItemCount-=count;
            var result=new List<InventorySlotChange>{new InventorySlotChange{Before=Copy(item),After=nextGround}};
            int left=count;
            // A whole item in an empty slot preserves identity, notes and nested references.
            // Merge only ordinary stackable data; runtime excludes special items.
            foreach(var row in compatible)
            {
                if(left<=0)break;
                var next=Copy(row);int n=Math.Min(left,stack-row.ItemCount.Value);next.ItemCount+=n;left-=n;
                result.Add(new InventorySlotChange{Before=Copy(row),After=next});
            }
            bool identity=nextGround==null;
            foreach(short slot in empty)
            {
                if(left<=0)break;
                int n=Math.Min(left,stack);left-=n;
                result.Add(new InventorySlotChange{After=new ItemsData{AutoId=identity?item.AutoId:0,DataId=owner,Location="inventory",SlotId=slot,ItemId=item.ItemId,ItemCount=n,ItemData=item.ItemData}});
                identity=false;
            }
            if(left!=0)return false;
            changes=result.ToArray();return true;
        }
        public static GroundDropResult Pickup(ServerBD db,int actor,string login,string name,Guid operation,GroundDropRow drop,ItemsData item,
            IReadOnlyList<ItemsData> scope,int stack,int carryLimit,GroundPosition actorPosition,DateTime now)
        {
            if(db==null||operation==Guid.Empty||!Valid(drop,item)||!CanPickup(drop,actorPosition,now)||!TryPickupPlan(actor,scope,item,stack,carryLimit,out var changes))return null;
            string op=operation.ToString("N"),owner="char_"+actor;
            var next=changes[0].After;int left=next?.ItemCount??0;
            GroundDropReceipt receipt=null;ItemsData[] after=null;
            bool ok=InventoryBatchStore.Apply(db,changes,preflight:()=>LockActor(db,actor,login,name,scope)&&OperationAvailable(db,op,actor,drop.Id)&&
                Same(drop,LockedGround(db,drop.Id))&&FactionResourceTransferStore.EqualScope(new[]{item},LockedScope(db,Owner(drop.Id))),sideEffect:()=>
            {
                after=ActorAfter(owner,scope,changes);
                receipt=Receipt(op,drop.Id,actor,2,item,item.ItemCount.Value-left,left,after,now);
                return (left>0||db.GetTable<GroundDropRow>().Where(x=>x.Id==drop.Id&&x.ItemSqlId==drop.ItemSqlId).Delete()==1)&&db.Insert(receipt)==1;
            });
            return ok?new GroundDropResult{Receipt=receipt,Ground=left>0?drop:null,Item=Copy(next),Changes=changes,ActorAfter=after}:null;
        }
        public static GroundDropReceipt Expire(ServerBD db,Guid operation,GroundDropRow drop,ItemsData item,DateTime now,bool adminRemove=false)
        {
            if(db==null||operation==Guid.Empty||!Valid(drop,item)||!adminRemove&&now<drop.Expires)return null;
            using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
            string op=operation.ToString("N");
            if(!Same(drop,LockedGround(db,drop.Id))||HasPending(db,0,drop.Id)||db.GetTable<GroundDropReceipt>().Any(x=>x.Operation==op)||
                !FactionResourceTransferStore.EqualScope(new[]{item},LockedScope(db,Owner(drop.Id))))return null;
            db.Notes.Where(x=>x.ItemId==item.AutoId).Delete();
            if(db.ItemsData.Where(x=>x.AutoId==item.AutoId).Delete()!=1||db.GetTable<GroundDropRow>().Where(x=>x.Id==drop.Id).Delete()!=1)return null;
            var receipt=Receipt(op,drop.Id,0,3,item,item.ItemCount.Value,0,Array.Empty<ItemsData>(),now);
            if(db.Insert(receipt)!=1)return null;
            tx.Commit();return receipt;
        }
        public static bool MarkPublished(ServerBD db,GroundDropReceipt r)
        {
            if(db==null||r==null||!Token(r.Operation)||!Token(r.DropId))return false;
            var actual=db.GetTable<GroundDropReceipt>().SingleOrDefault(x=>x.Operation==r.Operation);
            if(actual==null||actual.Published||actual.DropId!=r.DropId||actual.Actor!=r.Actor||actual.Direction!=r.Direction||
                actual.ItemSqlId!=r.ItemSqlId||actual.ItemId!=r.ItemId||actual.ItemData!=r.ItemData||actual.Amount!=r.Amount||
                actual.Remaining!=r.Remaining||actual.ActorHash!=r.ActorHash||actual.Created!=r.Created||
                actual.BackpackBagId!=r.BackpackBagId||actual.BackpackOwner!=r.BackpackOwner||actual.BackpackCapacity!=r.BackpackCapacity||
                actual.BackpackBeforeHash!=r.BackpackBeforeHash||actual.BackpackAfterHash!=r.BackpackAfterHash)return false;
            return db.GetTable<GroundDropReceipt>()
                .Where(x=>x.Operation==r.Operation&&x.DropId==r.DropId&&x.Actor==r.Actor&&x.Direction==r.Direction&&x.ItemSqlId==r.ItemSqlId&&
                    x.ItemId==r.ItemId&&x.ItemData==r.ItemData&&x.Amount==r.Amount&&x.Remaining==r.Remaining&&x.ActorHash==r.ActorHash&&x.Created==r.Created&&
                    x.BackpackBagId==r.BackpackBagId&&x.BackpackOwner==r.BackpackOwner&&x.BackpackCapacity==r.BackpackCapacity&&
                    x.BackpackBeforeHash==r.BackpackBeforeHash&&x.BackpackAfterHash==r.BackpackAfterHash&&!x.Published)
                .Set(x=>x.Published,true).Update()==1;
        }
        public static ItemsData ReadGround(ServerBD db,GroundDropRow d)
        {
            var rows=db.ItemsData.Where(x=>x.DataId==Owner(d.Id)).ToArray();
            return rows.Length==1&&Valid(d,rows[0])?rows[0]:null;
        }
        public static bool Reconcile(ServerBD db,GroundDropReceipt r)
        {
            if(r==null||r.Published||!Token(r.DropId)||r.Actor<0)return false;
            var d=db.GetTable<GroundDropRow>().SingleOrDefault(x=>x.Id==r.DropId);
            if(r.Remaining==0)
            {
                if(d!=null||db.ItemsData.Any(x=>x.DataId==Owner(r.DropId)))return false;
            }
            else
            {
                if(d==null||d.ItemSqlId!=r.ItemSqlId)return false;
                var item=ReadGround(db,d);
                if(item==null||item.ItemId!=r.ItemId||item.ItemCount!=r.Remaining||(item.ItemData??"")!=r.ItemData)return false;
            }
            bool backpack=r.BackpackBagId>0;
            if(!backpack&&(r.BackpackBagId!=0||r.BackpackOwner!=null||r.BackpackCapacity!=0||r.BackpackBeforeHash!=null||r.BackpackAfterHash!=null))return false;
            if(r.Actor==0)return !backpack;
            var actorRows=ScopeRows(db,"char_"+r.Actor,false);
            if(FactionResourceTransferStore.ScopeHash(actorRows)!=r.ActorHash)return false;
            if(!backpack)return true;
            if(r.Direction!=1||r.BackpackOwner!=BackpackOwner(r.BackpackBagId)||r.BackpackBeforeHash?.Length!=64||r.BackpackAfterHash?.Length!=64)return false;
            var bag=actorRows.SingleOrDefault(x=>x.AutoId==r.BackpackBagId);
            var rows=ScopeRows(db,r.BackpackOwner,false);
            return ValidBackpackBinding(r.Actor,bag,actorRows,r.BackpackCapacity,rows)&&FactionResourceTransferStore.ScopeHash(rows)==r.BackpackAfterHash;
        }
    }
}
