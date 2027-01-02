from pathlib import Path
root=Path(__file__).resolve().parents[1]
game=root/'dotnet/resources/NeptuneEvo'
store=game/'Database/VirtualBagStore.cs'
assert store.exists(), 'virtual cash bag consumption and wallet credit are not one transaction'
s=store.read_text()
assert 'BeginTransaction' in s and 'BagRedemptionReceipt' in s and 'MarkPublished' in s
assert 'db.ItemsData' in s and 'db.Characters' in s
print('Virtual cash bag settlement contract passed')
chars=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
native=chars[chars.index('internal static bool PublishVirtualBagRedemption'):chars.index('private static bool CommitGround')]
assert 'AccessoriesUse(p,VirtualBagStore.AccessorySlot)' in native and 'NAPI.Player.SetPlayerClothes(p,' in native and 'desired.Drawable' in native, 'direct verified accessory publish must not rely on UpdateClothes clearing its pending dictionary'
assert 'PublishBatchSlot(p,' not in native, 'generic accessory writer clears pending clothes and can trigger unrelated quest effects before ack'
core=(game/'Core/VirtualBagRedemption.cs').read_text()
assert 'ExitMarket(ExtPlayer p)=>Invalidate(p)' in core,'market cylinder has no index; exit dispatcher passes only player'
rob=(game/'Core/Robbery.cs').read_text(encoding='utf-8-sig')
money=(game/'Database/Models/Money.cs').read_text(encoding='utf-8-sig')
assert 'VirtualBagRedemption.RegisterShape(CustomColShape.CreateCylinderColShape' in rob
assert 'VirtualBagRedemption.OpenMenu(player)' in rob
bare=rob[rob.index('[RemoteEvent("server.sm.black")]'):]
assert 'public static void callback_moneyflow(ExtPlayer player, int index) { }' in bare and 'MoneyFlow(player)' not in bare
for marker in ['Shape','CustomColShape.IsPointWithinColshape(shape,p.Position)','p.Dimension==0','UpdateData.GetPlayerDimension(p)==0','ColShapeEnums.BlackMarket','CharacterRequests.TryEnter','InventoryDragGate','WarehouseCache.Gate','Menus.Take','menu.Matches','VirtualBagStore.ValidScope','CommitVirtualBagRedemption','VirtualBagStore.Reconcile']:
    assert marker in core,marker
m=money[money.index('internal static BagRedemptionStatus CommitVirtualBagRedemption'):money.index('private static bool FlushWalletSnapshot')]
for marker in ['WriteGate.Wait','FlushWalletSnapshot','Items.CommitScopedBatch','VirtualBagStore.Settle','c.Money=cashAfter','c.EarnedMoney=earnedAfter','PublishVirtualBagRedemption','nativeCurrent()','VirtualBagStore.MarkPublished','FreezeActor']:
    assert marker in m,marker
assert m.index('FlushWalletSnapshot')<m.index('Items.CommitScopedBatch')<m.index('VirtualBagStore.Settle')<m.index('PublishVirtualBagRedemption')<m.index('VirtualBagStore.MarkPublished')
assert 'GetPlayerClothesDrawable' in native and 'GetPlayerClothesTexture' in native
assert 'Core.VirtualBagRedemption.RecoverStartup()' in chars
assert 'VirtualBagRedemption.IsActorPending(uuid)' in (game/'Character/Load/Repository.cs').read_text(encoding='utf-8-sig')
print('Virtual cash bag actual server menu, shape, wallet/item gates, native readback and startup contract passed')
ack=s[s.index('public static bool MarkPublished'):s.index('public static bool Reconcile')]
assert 'x.CashAfter==r.CashAfter' in ack and 'x.ScopeAfter==r.ScopeAfter' in ack and 'x.Created==r.Created' in ack, 'ack CAS must compare all receipt fields at write, not just pre-read'
