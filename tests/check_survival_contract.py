"""Checks that the verified stores are connected to the real player entry points."""
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def read(path):return (root/path).read_text()
server='dotnet/resources/NeptuneEvo/'
runtime=read(server+'Character/SurvivalRuntime.cs')
store=read(server+'Database/SurvivalStore.cs')
inv=read(server+'Chars/Repository.cs')
disconnect=read(server+'Players/Disconnect/Repository.cs')
save=read(server+'Character/Save/Repository.cs')
assert 'Environment.TickCount64' in runtime and 'ReferenceEquals(s.Player.GetSessionData(),s.Session)' in runtime
assert 'client.survival.needs' in runtime and '[RemoteEvent' not in runtime
assert 'IsAFK' not in runtime and 'BalanceWritesOpen' not in runtime
assert 'WaitingNative.Token' in runtime and 'NeedsMainThread' in runtime
assert disconnect.index('SurvivalRuntime.Close')<disconnect.index('IsConnect = false')
assert 'SurvivalRuntime.FlushClosed' in save and 'SurvivalStateUncertain' in save
assert 'v.SurvivalRevision==healthRevision?savedHealth:v.Health' in save
assert 'row.SurvivalRevision==expected.Revision' in store and 'CompensationStore.Owns' in store
assert 'tx.Commit();' in store and 'SurvivalStoreStatus.NeedsHealth' in store
assert 'slot.Set(i=>i.ItemCount,i=>i.ItemCount).Update()!=1' in store
food=inv[inv.index('private static void ConsumeSurvivalItem'):inv.index('private static void PlayCommittedFoodEffect')]
assert food.index('FlushBeforeConsume')<food.index('SurvivalStore.Consume')<food.index('PlayCommittedFoodEffect')
assert 'Items.CommitBatch' in food and 'ExactActor' in food and 'InventoryAccess.CanRead' in food
call=inv.index('ConsumeSurvivalItem(player,ArrayName,Index,Item)')
assert 'return;' in inv[call:call+100]
assert 'client.survival.needs' in read('src_client/player/survival-needs.js')
assert 'survivalNeeds' in read('src_cef/src/store/chars.js')
assert 'SurvivalNeeds' in read('src_cef/src/views/player/hudevo/elements/placetime.svelte')
print('Survival runtime, inventory, persistence, HUD contract passed.')
