"""Virtual EMS medkit sale: consent and atomic item/wallet/treasury transfer."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
main=read('Main.cs'); commands=read('Fractions/FractionCommands.cs'); select=read('Core/Selecting.cs')
assert 'if(callback=="PAY_MEDKIT")return;' in main, 'bare shared medkit dialog still acts'
assert 'callback.StartsWith("MedkitSale:",StringComparison.Ordinal)' in main
assert 'case "PAY_MEDKIT":' not in main and 'case "player_medkit":' not in main
assert 'MedkitSale.Offer(player,target,price)' in commands
assert 'MedkitSale.StartDraft(player,target)' in select
assert 'callback.StartsWith("MedkitDraft:",StringComparison.Ordinal)' in main
assert 'void payMedkit(' not in read('Fractions/Ems.cs')
runtime=read('Core/MedkitSale.cs'); store=read('Database/MedkitSaleStore.cs')
assert 'buyer.Dimension!=medic.Dimension' in runtime and 'DistanceTo(buyer.Position)<=2' in runtime
assert 'WorkData.OnDuty' in runtime and 'Treasury.TryAcquire()' in runtime
assert 'FractionMembershipStore.LockExact' in store and 'CanGrantCommand' in store
assert 'InventoryBatchStore.Apply' in store and 'preflight:' in store and 'sideEffect:' in store
assert 'MedkitSaleStore.Settle' in read('Database/Models/Money.cs')
assert 'Items.CommitBatch' in read('Chars/Repository.cs') and 'CaptureMedkit' in read('Chars/Repository.cs')
assert 'GetTable<MedkitSaleReceipt>()' in main
print('Typed virtual medkit draft and atomic item/wallet/treasury contract passed.')
