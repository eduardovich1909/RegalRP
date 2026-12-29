from pathlib import Path
root=Path(__file__).resolve().parents[1]
game=root/'dotnet/resources/NeptuneEvo'
p=game/'Database/PublicSafeLootStore.cs'
assert p.exists(), 'public virtual safe bag grant and source counter currently are not one transaction'
s=p.read_text()
assert 'BeginTransaction' in s and 'SafeLootReceipt' in s and 'MarkPublished' in s
assert 'Remaining' in s and 'Revision' in s and 'db.ItemsData' in s
print('Public safe durable contents and bag conservation contract passed')
rob=(game/'Core/Robbery.cs').read_text(encoding='utf-8-sig')
core=(game/'Core/PublicSafeCycle.cs').read_text()
chars=(game/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
opening=(game/'Database/PublicSafeStore.cs').read_text()
ground=(game/'Database/GroundDropStore.cs').read_text()
loot=rob[rob.index('public void Loot(ExtPlayer player)'):rob.index('public void Countdown()')]
assert 'PublicSafeCycle.Claim(player,this)' in loot and 'ChangeAccessoriesItem' not in loot and 'SafeLoot -=' not in loot
assert 'if (safe.IsOpen) safe.Loot(player)' in rob,'retain actual server shape interaction entry'
context=core[core.index('private static PublicSafeLootSnapshot CaptureLoot'):core.index('internal static void Close(Safe safe)')]
for marker in ['Near(p,safe)','safe.CaptureLootRound()','safe.OpenConfig.Copy()','CharacterRequests.TryEnter','InventoryDragGate','WarehouseCache.Gate','PublicSafeLootStore.Same','CommitPublicSafeLoot','safe.ApplyLootReceipt']:
    assert marker in context,marker
assert 'CaptureFactionAuthority' not in context and 'IS_MASK' not in context,'open safe loot remains public, not opener-only'
commit=chars[chars.index('internal static bool CommitPublicSafeLoot'):chars.index('internal static IReadOnlyList<ItemsData> CaptureVirtualBagScope')]
for marker in ['CommitScopedBatch','PublicSafeLootStore.Claim','PublishPublicSafeLootInventory','publishCounter(r)','PublicSafeLootStore.MarkPublished','Freeze()']:
    assert marker in commit,marker
assert commit.index('PublicSafeLootStore.Claim')<commit.index('PublishPublicSafeLootInventory')<commit.index('publishCounter(r)')<commit.index('PublicSafeLootStore.MarkPublished')
native=chars[chars.index('private static bool PublishPublicSafeLootInventory'):chars.index('internal static bool CommitPublicSafeLoot')]
assert 'NAPI.Player.GetPlayerClothesDrawable' in native and 'NAPI.Player.GetPlayerClothesTexture' in native and 'result.ActorAfter' in native
assert 'OpenRound.Remaining=r.RemainingAfter' in loot and 'OpenRound.Revision=r.RevisionAfter' in loot
startup=core[core.index('internal static void RecoverStartup'):core.index('internal static bool Near')]
assert startup.index('PublicSafeLootStore.Reconcile')<startup.index('PublicSafeStore.CloseRound')
assert 'PublicSafeLootStore.HasPending' in opening and 'VirtualBagStore.HasPending(db,actor)' in ground and 'PublicSafeStore.HasPending(db,actor,0)' in ground
migration=(root/'database/migrations/20261229_public_safe_loot.sql').read_text()
assert 'remaining INT NOT NULL DEFAULT 0' in migration and 'revision BIGINT UNSIGNED NOT NULL DEFAULT 0' in migration and 'UPDATE public_safe_attempts SET remaining=loot' not in migration
print('Public safe actual interaction, public access, exact native bag/revision publication and startup recovery contract passed')
assert 'Revision<=(ulong)(Initial-Remaining)' in s, 'round revision cannot exceed the number of positive units already deducted'
