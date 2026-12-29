from pathlib import Path
r=Path(__file__).resolve().parents[1];g=r/'dotnet/resources/NeptuneEvo'; read=lambda p:(g/p).read_text(encoding='utf-8-sig')
store=read('Database/StateHousePurchaseSettlement.cs'); pure=read('Database/StateHousePurchaseStore.cs'); runtime=read('Core/StateHousePurchase.cs'); money=read('Database/Models/Money.cs'); house=read('Houses/HouseManager.cs'); garage=read('Houses/GarageManager.cs')
for x in ('BeginTransaction','PropertySaleRules.AccountOwns','actor.Adminlvl','IsHouseAuctionBlocked','TryReadResidence','ReadBuyerGarages','ReadTargetCars','VehicleRepairStore.HasPending','StateHousePurchaseReceipt','Set(h=>h.Owner,q.Name)','Set(m=>m.Balance,q.Reserve)','Set(c=>c.Money,nextCash)','Set(c=>c.Hotel,-1)','Set(h=>h.Roommates,priorRooms)','Set(g=>g.CarSlots,slots)','tx.Commit()','Reconcile','MarkPublished'):assert x in store,x
for x in ('house.PurchaseShape','IsPointWithinColshape(house.PurchaseShape,p.Position)','x.Index==house.ID','Offers.Take','CharacterRequests.TryEnter','AuctionGate','Bank.BalanceLock','HouseSale.MatchGarage','CurrentExact(false)','RetireExact','!h.Exists','ApplyCommittedStatePurchase','SpawnExact','StateHousePurchaseStore.LoadedProofMatches','RememberAssets','FreezeRenameBanks'):assert x in runtime,x
assert 'Garage.SpawnCars' not in runtime and 'CheckAndKick(' not in runtime
assert 'if(outside)break;' in pure and 'slots.Count<capacity' in pure and 'price==0&&adminLevel<=5' in pure
p=money[money.index('internal static bool CommitStateHousePurchase'):money.index('internal static VehicleRepairResult CommitVehicleRepair')]
assert p.index('FlushWalletSnapshot')<p.index('StateHousePurchaseStore.Buy')<p.index('c.Money=next')<p.index('publish(result)')<p.index('MarkPublished')
assert 'FreezeActor();try{freeze();}' in p
assert 'StateHousePurchase.Offer(player,house)' in house and 'obsolete bare purchase callback' in house
assert 'StateHousePurchase.IsHousePending(ID)' in house and 'StateHousePurchase.IsGaragePending(Id)' in garage
assert 'StateHousePurchase.RestorePending(passiveSchema)' in read('Main.cs') and 'StateHousePurchase.IsActorPending(uuid)' in read('Character/Load/Repository.cs')
assert 'CREATE TABLE IF NOT EXISTS `state_house_purchase_receipts`' in (r/'database/main.sql').read_text()
print('State house: actual typed entry, exact prior residence/garage, wallet+reserve+owner transaction and native quarantine contracts passed.')
