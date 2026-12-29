using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using global::Database;
using LinqToDB;
using LinqToDB.Mapping;

namespace NeptuneEvo.Database
{
 public sealed class FurnitureCraftQuote
 {
    public FurnitureTradeQuote Furniture;
    public IReadOnlyDictionary<short,int> Recipe;
 }
 public sealed class FurnitureCraftPlan
 {
    public FurnitureTradePlan Furniture;
    public IReadOnlyList<InventorySlotChange> Changes;
    public ItemsData[] After;
 }
 [Table("furniture_craft_receipts")]
 public sealed class FurnitureCraftReceipt
 {
    [Column("operation"),PrimaryKey] public string Operation{get;set;}
    [Column("actor")] public int Actor{get;set;}
    [Column("login")] public string Login{get;set;}
    [Column("owner")] public string Owner{get;set;}
    [Column("house_id")] public int House{get;set;}
    [Column("house_type")] public int HouseType{get;set;}
    [Column("market_price")] public int MarketPrice{get;set;}
    [Column("bank_id")] public int Bank{get;set;}
    [Column("garage_id")] public int Garage{get;set;}
    [Column("healkit")] public bool Healkit{get;set;}
    [Column("alarm")] public bool Alarm{get;set;}
    [Column("item_id")] public int Id{get;set;}
    [Column("name")] public string Name{get;set;}
    [Column("model")] public string Model{get;set;}
    [Column("storage")] public bool Storage{get;set;}
    [Column("catalog_price")] public int CatalogPrice{get;set;}
    [Column("cash")] public int Cash{get;set;}
    [Column("db_earned")] public ulong DbEarned{get;set;}
    [Column("recipe")] public string Recipe{get;set;}
    [Column("scope_before")] public string ScopeBefore{get;set;}
    [Column("scope_after")] public string ScopeAfter{get;set;}
    [Column("changes")] public string Changes{get;set;}
    [Column("furniture_before")] public string Before{get;set;}
    [Column("furniture_after")] public string After{get;set;}
    [Column("created")] public DateTime Created{get;set;}
    [Column("published")] public bool Published{get;set;}
 }
 public sealed class FurnitureCraftResult
 {
    public FurnitureCraftReceipt Receipt;
    public FurnitureCraftPlan Plan;
 }
 public static class FurnitureCraftStore
 {
    // Exact existing virtual furniture catalog resource IDs. Recipe amounts
    // come only from the current server catalog, never a client-selected amount.
    private static readonly HashSet<short> Materials=new HashSet<short>{238,239,241,242,245,246,247};
    public static bool ValidRecipe(IReadOnlyDictionary<short,int> recipe)=>recipe!=null&&recipe.Count>0&&recipe.Count<=Materials.Count&&recipe.All(x=>Materials.Contains(x.Key)&&x.Value>0);
    public static string RecipeJson(IReadOnlyDictionary<short,int> recipe)=>ValidRecipe(recipe)?AdminClearVehicleStore.SerializeSlots(recipe.OrderBy(x=>x.Key).Select(x=>new KeyValuePair<int,int>(x.Key,x.Value))):null;
    public static bool SameRecipe(IReadOnlyDictionary<short,int> a,IReadOnlyDictionary<short,int> b)=>ValidRecipe(a)&&ValidRecipe(b)&&a.Count==b.Count&&a.All(x=>b.TryGetValue(x.Key,out int count)&&count==x.Value);
    public static bool Valid(FurnitureCraftQuote q)=>q!=null&&q.Furniture!=null&&q.Furniture.Mode==0&&FurnitureTradeStore.Valid(q.Furniture)&&ValidRecipe(q.Recipe);
    public static bool TryPlan(FurnitureCraftQuote q,IReadOnlyList<ItemsData> scope,out FurnitureCraftPlan plan)
    {
        plan=null;if(!Valid(q)||!FactionResourceTransferStore.ValidScopeFor(q.Furniture.Property.Actor,scope))return false;
        var changes=new List<InventorySlotChange>();
        foreach(var ingredient in q.Recipe.OrderBy(x=>x.Key))
        {
            int remaining=ingredient.Value;
            // Only the character's ordinary inventory can pay this recipe.
            // All other owned slots remain in the exact equality proof.
            foreach(var source in scope.Where(x=>x.Location=="inventory"&&x.ItemId==ingredient.Key).OrderBy(x=>x.SlotId).ThenBy(x=>x.AutoId))
            {
                if(remaining==0)break;
                var before=FactionResourceTransferStore.Copy(source);int used=Math.Min(remaining,before.ItemCount.Value);remaining-=used;
                ItemsData after=null;if(used<before.ItemCount.Value){after=FactionResourceTransferStore.Copy(before);after.ItemCount-=used;}
                changes.Add(new InventorySlotChange{Before=before,After=after});
            }
            if(remaining!=0)return false;
        }
        if(changes.Count==0||changes.Any(x=>x.Before==null)||changes.Select(x=>x.Before.AutoId).Distinct().Count()!=changes.Count)return false;
        var remainingRows=scope.Where(x=>!changes.Any(c=>c.Before.AutoId==x.AutoId)).Select(FactionResourceTransferStore.Copy).Concat(changes.Where(x=>x.After!=null).Select(x=>x.After)).OrderBy(x=>x.AutoId).ToArray();
        if(!FactionResourceTransferStore.ValidScopeFor(q.Furniture.Property.Actor,remainingRows))return false;
        foreach(var ingredient in q.Recipe)
        {
            long old=scope.Where(x=>x.Location=="inventory"&&x.ItemId==ingredient.Key).Sum(x=>(long)x.ItemCount.Value);
            long after=remainingRows.Where(x=>x.Location=="inventory"&&x.ItemId==ingredient.Key).Sum(x=>(long)x.ItemCount.Value);
            if(old-after!=ingredient.Value)return false;
        }
        var furniture=FurnitureTradeStore.Plan(q.Furniture);if(furniture==null)return false;
        plan=new FurnitureCraftPlan{Furniture=furniture,Changes=changes,After=remainingRows};return true;
    }
    public static bool HasPending(ServerBD db,int actor,int house)=>db==null||db.GetTable<FurnitureCraftReceipt>().Any(x=>!x.Published&&(x.Actor==actor||x.House==house));
    public static FurnitureCraftResult Settle(ServerBD db,FurnitureCraftQuote quote,Guid operation,IReadOnlyList<ItemsData> scope,int cash,ulong runtimeEarned,DateTime now)
    {
        if(db==null||operation==Guid.Empty||cash<0||!TryPlan(quote,scope,out var expected))return null;
        var q=quote.Furniture;var p=q.Property;string login=PurchaseStore.ExactAccount(db,p.Login);
        if(login==null)return null;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        var accounts=db.Accounts.Where(x=>x.Login==login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),p.Actor))return null;
        var chars=db.Characters.Where(x=>x.Uuid==p.Actor&&!x.IsDelete&&x.Money==cash);
        if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return null;
        var c=chars.Single();ulong earned=c.Earnedmoney??0;
        if(c.Firstname+"_"+c.Lastname!=p.Owner||(c.Demorgan??0)>0||earned>runtimeEarned||db.GetTable<InventoryTradeRow>().Any(x=>x.State==0&&(x.First==p.Actor||x.Second==p.Actor))||
            !HouseUpgradeStore.LockHouse(db,p,out _)||HasPending(db,p.Actor,p.House)||FurnitureTradeStore.HasPending(db,p.Actor,p.House)||db.GetTable<FurnitureCraftReceipt>().Any(x=>x.Operation==operation.ToString("N"))||!FurnitureTradeStore.StorageEmpty(db,p.House,q.Id))return null;
        var furniture=db.Furniture.Where(x=>x.Uuid==p.House);if(furniture.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1||!FurnitureTradeStore.SameFurniture(furniture.Single().Furniture,q.Before))return null;
        var actual=FactionResourceTransferStore.ScopeLocked(db,"char_"+p.Actor);
        if(!FactionResourceTransferStore.ValidScopeFor(p.Actor,actual)||!FactionResourceTransferStore.EqualScope(scope,actual)||!TryPlan(quote,actual,out var plan)||!FactionResourceTransferStore.EqualScope(plan.After,expected.After))return null;
        // This primitive only applies the exact already-locked negative recipe
        // changes. The generic inventory batch conservation rules are unchanged.
        FactionResourceTransferStore.ApplyLockedPlan(db,new ResourceTransferPlan{Changes=plan.Changes});
        if(furniture.Set(x=>x.Furniture,plan.Furniture.After).Update()!=1)throw new InvalidOperationException("Furniture recipe grant changed.");
        var confirmed=FactionResourceTransferStore.ScopeLocked(db,"char_"+p.Actor);
        if(!FactionResourceTransferStore.ValidScopeFor(p.Actor,confirmed)||!FactionResourceTransferStore.EqualScope(plan.After,confirmed)||!FurnitureTradeStore.StorageEmpty(db,p.House,q.Id))throw new InvalidOperationException("Furniture exact recipe readback changed.");
        var r=new FurnitureCraftReceipt{Operation=operation.ToString("N"),Actor=p.Actor,Login=login,Owner=p.Owner,House=p.House,HouseType=p.Type,MarketPrice=p.MarketPrice,Bank=p.Bank,Garage=p.Garage,Healkit=p.Healkit,Alarm=p.Alarm,Id=q.Id,Name=q.Name,Model=q.Model,Storage=q.Storage,CatalogPrice=q.CatalogPrice,Cash=cash,DbEarned=earned,Recipe=RecipeJson(quote.Recipe),ScopeBefore=FactionResourceTransferStore.ScopeHash(scope),ScopeAfter=FactionResourceTransferStore.ScopeHash(confirmed),Changes=FactionResourceTransferStore.ChangeJson(plan.Changes),Before=q.Before,After=plan.Furniture.After,Created=now.AddTicks(-(now.Ticks%TimeSpan.TicksPerSecond))};
        if(db.Insert(r)!=1)throw new InvalidOperationException("Furniture recipe receipt failed.");tx.Commit();return new FurnitureCraftResult{Receipt=r,Plan=plan};
    }
    public static bool MarkPublished(ServerBD db,FurnitureCraftReceipt r)=>db!=null&&r!=null&&!r.Published&&db.GetTable<FurnitureCraftReceipt>().Where(x=>x.Operation==r.Operation&&!x.Published&&x.Actor==r.Actor&&x.Login==r.Login&&x.Owner==r.Owner&&x.House==r.House&&x.HouseType==r.HouseType&&x.MarketPrice==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage&&x.Healkit==r.Healkit&&x.Alarm==r.Alarm&&x.Id==r.Id&&x.Name==r.Name&&x.Model==r.Model&&x.Storage==r.Storage&&x.CatalogPrice==r.CatalogPrice&&x.Cash==r.Cash&&x.DbEarned==r.DbEarned&&x.Recipe==r.Recipe&&x.ScopeBefore==r.ScopeBefore&&x.ScopeAfter==r.ScopeAfter&&x.Changes==r.Changes&&x.Before==r.Before&&x.After==r.After&&x.Created==r.Created).Set(x=>x.Published,true).Update()==1;
    public static bool Reconcile(ServerBD db,FurnitureCraftReceipt r)
    {
        if(db==null||r==null||r.Published||PurchaseStore.ExactAccount(db,r.Login)!=r.Login)return false;
        var recipe=AdminClearVehicleStore.ParseSlots(r.Recipe);
        if(recipe==null||recipe.Keys.Any(k=>k>short.MaxValue)||!ValidRecipe(recipe.ToDictionary(x=>(short)x.Key,x=>x.Value)))return false;
        using var tx=db.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        var accounts=db.Accounts.Where(x=>x.Login==r.Login);if(accounts.Set(x=>x.Redbucks,x=>x.Redbucks).Update()!=1||!PropertySaleRules.AccountOwns(accounts.Single(),r.Actor))return false;
        var chars=db.Characters.Where(x=>x.Uuid==r.Actor&&!x.IsDelete&&x.Money==r.Cash&&(x.Earnedmoney??0UL)==r.DbEarned);
        if(chars.Set(x=>x.Money,x=>x.Money).Update()!=1)return false;var c=chars.Single();if(c.Firstname+"_"+c.Lastname!=r.Owner)return false;
        var houses=db.Houses.Where(x=>x.Id==r.House.ToString()&&x.Owner==r.Owner&&x.Type==r.HouseType&&x.Price==r.MarketPrice&&x.Bank==r.Bank&&x.Garage==r.Garage);
        if(houses.Set(x=>x.Owner,x=>x.Owner).Update()!=1)return false;var h=houses.Single();if(h.Owner!=r.Owner||(h.Healkit??0)!=(r.Healkit?1:0)||h.Alarm!=(r.Alarm?1:0))return false;
        var furniture=db.Furniture.Where(x=>x.Uuid==r.House);if(furniture.Set(x=>x.Uuid,x=>x.Uuid).Update()!=1||!FurnitureTradeStore.SameFurniture(furniture.Single().Furniture,r.After)||!FurnitureTradeStore.StorageEmpty(db,r.House,r.Id))return false;
        var scope=FactionResourceTransferStore.ScopeLocked(db,"char_"+r.Actor);
        if(!FactionResourceTransferStore.ValidScopeFor(r.Actor,scope)||FactionResourceTransferStore.ScopeHash(scope)!=r.ScopeAfter||!MarkPublished(db,r))return false;
        tx.Commit();return true;
    }
 }
}
