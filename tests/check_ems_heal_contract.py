"""Virtual EMS treatment consent: server geometry, exact payment and durable health."""
from pathlib import Path
src=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
main=read('Main.cs'); commands=read('Fractions/FractionCommands.cs'); select=read('Core/Selecting.cs')
assert 'if(callback=="PAY_HEAL")return;' in main,'bare heal dialog still mutates shared offer state'
assert 'callback.StartsWith("EmsHeal:",StringComparison.Ordinal)' in main
assert 'case "PAY_HEAL":' not in main and 'case "player_heal":' not in main
assert 'EmsHeal.Offer(player,target,price)' in commands and 'EmsHeal.StartDraft(player,target)' in select
assert 'callback.StartsWith("EmsHealDraft:",StringComparison.Ordinal)' in main
assert 'void payHeal(' not in read('Fractions/Ems.cs')
runtime=read('Core/EmsHeal.cs'); store=read('Database/EmsHealStore.cs'); money=read('Database/Models/Money.cs')
assert 'InsideSafeZone' not in runtime and 'EmsHealRules.InHospital' in runtime
assert 'ReferenceEquals(medic.Vehicle,patient.Vehicle)' in runtime and 'RankToAccess.Heal' in runtime
assert 'SurvivalRuntime.FlushBeforeConsume' in runtime and 'CharacterRequests.TryEnter' in runtime
assert 'FractionMembershipStore.LockExact' in store and 'CanGrantCommand' in store
assert 'SurvivalRevision' in store and 'Set(c=>c.Health,100)' in store and 'db.Insert(receipt)' in store
assert 'EmsHealStore.Settle' in money and 'EmsHealStore.MarkPublished' in money
assert money.index('patient.Health=100',money.index('internal static EmsHealStatus CommitEmsHeal'))>money.index('EmsHealStore.Settle',money.index('internal static EmsHealStatus CommitEmsHeal'))
assert 'SurvivalStateUncertain=true' in money and 'GetTable<EmsHealReceipt>()' in main
print('Typed virtual EMS heal, authoritative geometry and durable health/payment contract passed.')
