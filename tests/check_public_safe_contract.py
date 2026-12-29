from pathlib import Path
root=Path(__file__).resolve().parents[1]
game=root/'dotnet/resources/NeptuneEvo'
store=game/'Database/PublicSafeStore.cs'
assert store.exists(), 'public safe currently has no durable one-time opening/lockpick receipt'
s=store.read_text()
assert 'BeginTransaction' in s and 'SafeAttemptReceipt' in s and 'MarkPublished' in s
assert 'db.Safes' in s and 'db.ItemsData' in s
print('Public safe one-time opening and exact source contract passed')
core=(game/'Core/PublicSafeCycle.cs').read_text()
rob=(game/'Core/Robbery.cs').read_text(encoding='utf-8-sig')
chars=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
assert 'Quarantine()' in core and 'internal void Quarantine()' in rob, 'uncertain native opening must stop exact latent timer and prevent legacy loot'
assert 'CharacterRequests.TryEnter(c.UUID)' in core[core.index('internal static void CancelOnDisconnect'):core.index('[RemoteEvent("server.safe.dial")]')], 'disconnect penalty must coordinate actor request gate too'
loot=rob[rob.index('public void Loot(ExtPlayer player)'):rob.index('public void Countdown()')]
assert 'RoundPublished' in loot and 'ConfirmOpen(receipt)' in core, 'legacy loot is not exposed until exact opening receipt has been acknowledged'
old=rob[rob.index('[RemoteEvent("dialPress")]'):rob.index('[Interaction(ColShapeEnums.HouseSafe)]')]
assert 'HouseManager.houseHijack(player,arguments)' in old and 'SafeLoot' not in old and 'SetDoorOpen' not in old
assert 'server.safe.dial' in core and 'attempt.Step(token,angle' in core and 's.CurrentStage=-1' in core
for marker in ['CustomColShape.IsPointWithinColshape(shape,p.Position)','p.Dimension==0','UpdateData.GetPlayerDimension(p)==0','s.TempSafeID==safe.ID','ColShapeEnums.HouseSafe','safe.Occupier','GovernmentFuel.CaptureFactionAuthority','p.GetSharedData<bool>("IS_MASK")','Partner(p)','CharacterRequests.TryEnter','InventoryDragGate','MembershipGate','SafeRNG.Next(min,max)','CommitPublicSafeAttempt','PublicSafeStore.Reconcile','PublicSafeStore.CloseRound']:
    assert marker in core,marker
assert 'Convert.ToInt32(Row["id"])' in rob and 'new Safe(config,safePos)' in rob and 'new Safe(i,' not in rob
assert 'PublicSafeStore.CreateConfig' in rob and 'PublicSafeStore.RemoveConfig' in rob
assert 'public int SafeLoot { get; private set; }' in rob and 'SafeLoot=receipt.Loot' in rob
assert 'DoorAt(Rotation+105f)' in rob and 'RoundPublished=true' in rob
commit=chars[chars.index('internal static bool CommitPublicSafeAttempt'):chars.index('internal static IReadOnlyList<ItemsData> CaptureVirtualBagScope')]
for marker in ['CommitScopedBatch','PublicSafeStore.Settle','PublishBatchSlot','publish(committed)','PublicSafeStore.MarkPublished','Freeze()']:
    assert marker in commit,marker
assert commit.index('PublicSafeStore.Settle')<commit.index('PublishBatchSlot')<commit.index('publish(committed)')<commit.index('PublicSafeStore.MarkPublished')
assert 'Core.PublicSafeCycle.RecoverStartup()' in chars
assert 'Core.PublicSafeCycle.CancelOnDisconnect(player)' in (game/'Players/Disconnect/Repository.cs').read_text(encoding='utf-8-sig')
cef=(root/'src_cef/src/views/player/breakingLock/index.svelte').read_text()
assert '''executeClient ("dial", 'call', true, rot)''' in cef and '''executeClient ("dial", 'call', false, rot)''' in cef
print('Public safe actual registered shape, exact identity, actor/stage, lockpick receipt and native open acknowledgement contract passed')
assert 'PublicSafeStore.TryLootAmount' in loot and 'VirtualBagStore.TryValue' in loot, 'legacy claim amount must be positive and bounded by remaining and canonical bag capacity'
assert 'if(!Chars.Repository.ChangeAccessoriesItem' in loot, 'failed new bag creation must not decrement finite in-memory source'
assert loot.index('SetItemData(player, "accessories", 8, Bags, true)') < loot.index('SafeLoot -= money;') < loot.index('DataName.InSumkeLefts'), 'legacy source decrement must not be skipped by notification after successful metadata publication'
assert loot.count('SafeLoot -= money;')==2, 'each confirmed legacy branch accounts once before cosmetic side effects'
assert 'lock(Chars.Repository.InventoryDragGate)' in loot, 'legacy finite claim and opening share server inventory serialization gate until durable A2'
close=core[core.index('internal static void Close(Safe safe)'):]
assert 'lock(Chars.Repository.InventoryDragGate)' in close, 'legacy loot and round close must not race'
