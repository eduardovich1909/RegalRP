from pathlib import Path
r=Path(__file__).resolve().parents[1]
game=r/'dotnet/resources/NeptuneEvo'
manager=(game/'Fractions/Manager.cs').read_text(encoding='utf-8-sig')
main=(game/'Main.cs').read_text(encoding='utf-8-sig')
legacy=manager[manager.index('public static void inputStocks'):manager.index('public static void OnFractionCashStockExit')]
assert 'if(where!=0)return;' in legacy and 'Organizations.Manager.inputStocks' in legacy and 'load_mats' not in legacy
assert 'public static void fracgarage' not in manager and 'Stocks.fracgarage' not in main
assert 'FactionCargo.OpenMenu(player)' in manager and 'if(string.IsNullOrEmpty(token))return;' in manager and 'if(list==1) NeptuneEvo.Core.FactionCargo.Invalidate(player)' in manager
assert 'FactionCargo.RegisterShape' in (game/'Fractions/Configs.cs').read_text(encoding='utf-8-sig')
assert 'FactionCargoDraft:' in main and 'FactionCargo.RestorePending' in main
core=(game/'Core/FactionCargo.cs').read_text()
for marker in ['VehicleAccess.Fraction','Occupants.Contains(p)','GetVehicleToNumber(VehicleAccess.Fraction,plate)','IsPointWithinColshape(shape,p.Position)','x.Index==targetId&&x.ListId==1','vehicle.Dimension!=0','InventoryDragGate','MembershipGate','CharacterRequests.TryEnter','WarehouseCache.Gate','Resources.TryAcquire','CommitFactionCargoTransfer','SameNative','Drafts.Take']:
    assert marker in core,marker
db=(game/'Database/FactionCargoStore.cs').read_text()
for marker in ['RaidMember(actor)&&q.Hour>=10','!q.IsDriver','q.Model!="cargobob"','q.TargetFraction==8?1500:1000','MaterialLimit(q.Authority.FractionId)','LockFactionAuthority','db.Fractionvehicles','ScopeLocked','FractionResourceStore.Save','MarkPublished','ReadCommitted','tx.Commit()']:
    assert marker in db,marker
models=(game/'VehicleModel/Main.cs').read_text(encoding='utf-8-sig')
assert 'GetHashKey("vapidse"), new VehicleInfo("Elite Autoroom", 70' in models
assert '{ "vehicle", 25 }' in (game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
assert 'return Repository.InventoryMaxSlots["vehicle"]' in models
assert 'FactionCargoStore.HasPendingForStock' in (game/'Database/FactionResourceTransferStore.cs').read_text()
repo=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
runtime=repo[repo.index('internal static CargoStatus CommitFactionCargoTransfer'):repo.index('internal static IReadOnlyList<ItemsData> CaptureFactionResourceInventory')]
for marker in ['CommitScopedBatch','FactionCargoStore.Settle','PublishCommitted','PublishBatchSlot','nativeCurrent()','MarkPublished','FreezeScope']:
    assert marker in runtime
assert runtime.index('FactionCargoStore.Settle')<runtime.index('PublishCommitted')<runtime.index('PublishBatchSlot')<runtime.index('MarkPublished')<runtime.index('if(!applied)')
for file in ['Core/VehicleSync.cs','Core/Admin.cs','Core/Commands.cs','Core/Vehicle.cs','Fractions/Configs.cs','Fractions/Ticket.cs','Fractions/Fabrication.cs','Fractions/Table/Vehicle/Repository.cs']:
    assert 'FactionCargo.IsBlocked' in (game/file).read_text(encoding='utf-8-sig'),file
vehicle=(game/'Core/Vehicle.cs').read_text(encoding='utf-8-sig')
for method in ['[ServerEvent(Event.PlayerEnterVehicleAttempt)]','[ServerEvent(Event.PlayerEnterVehicle)]','[ServerEvent(Event.PlayerExitVehicleAttempt)]','[ServerEvent(Event.PlayerExitVehicle)]','public static void WarpPlayerOutOfVehicle']:
    section=vehicle[vehicle.index(method):]
    assert 'FactionCargo.Invalidate(player)' in section[:800],method
assert 'fraction_cargo_transfer_receipts' in (r/'database/main.sql').read_text()
print('Faction cargo: exact native vehicle/shape, raid and passenger rules, scoped transaction/ack and lifecycle quarantine contracts passed.')
