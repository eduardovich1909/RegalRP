from pathlib import Path
r=Path(__file__).resolve().parents[1]/"dotnet/resources/NeptuneEvo"
main=(r/"Main.cs").read_text(encoding="utf-8-sig")
manager=(r/"Houses/HouseManager.cs").read_text(encoding="utf-8-sig")
assert 'StartsWith("HouseSale:",StringComparison.Ordinal)' in main, "House confirmation must use an exact one-use token"
assert 'callback.Length!=42' in main and 'Guid.TryParseExact(callback.Substring(10),"N"' in main
assert 'Core.HouseSale.Confirm(player,houseDealToken,yes&&!IHaveDemorgan(player,true))' in main
assert 'acceptHouseSell(player)' not in main
assert 'Core.HouseSale.Offer(player,target,price)' in manager
assert 'MoneySystem.Wallet.Change(player, -price)' not in manager[manager.index('public static void OfferHouseSell'):]
sale=(r/"Core/HouseSale.cs").read_text()
assert 'BusinessSale.Intents.Issue(PropertyDealKind.House' in sale and 'BusinessSale.Intents.Take(PropertyDealKind.House' in sale
assert 'Money.CommitTrade' in sale and 'HouseSaleStore.Buy' in sale
assert 'ApplyCommittedDirectSale' in sale and 'ClearOwner(' not in sale and 'SetOwner(' not in sale
assert 'VehicleAccess.Garage' in sale and 'VehicleStreaming.DeleteVehicle(handle)' in sale
assert 'ReadBuyerCars' in sale and 'ReadBuyerGarages' in sale and 'ReadSlotCars' in sale
assert 'BlockAsset(AuctionType.House' in sale and 'BalanceWritesOpen=false' in sale
assert 'SafeGarageEntity' in sale and 'local.Access==VehicleAccess.Garage' in sale and 'local.NumberPlate==number' in sale
assert 'VehicleStreaming.VehiclesDelele.Contains(handle)' in sale, "Reject pending native deletion"
assert 'NativeGarage(number)==null' in sale, "Verify exact old garage registry removed before publishing new slots"
assert 'OtherDealPending(intent.Seller,intent.Buyer)' in sale, "Recheck competing deals after consuming token"
assert 'HouseManager.GetHouse(p)!=null' in manager, "Do not clear unrelated owned/resident home blips"
assert 'TargetGarageScopeIsComplete' in sale and 'VehicleNumberToHandle[VehicleAccess.Garage]' in sale
assert 'VehicleNumberToHandle[VehicleAccess.Personal]' in sale, "Reject unexpected personal entities inside target interior"
assert 'SpawnCommittedCar' in sale and 'SafeGarageEntity(c.Number,c.Id,created' in sale, "Verify native publication"
store=(r/"Database/HouseSaleStore.cs").read_text()
assert 'type>=0&&type<=9' in store, "Reject unknown house type"
assert 'h.Type<HouseManager.HouseTypeList.Count' in sale
print("22 house sale source contracts passed")
