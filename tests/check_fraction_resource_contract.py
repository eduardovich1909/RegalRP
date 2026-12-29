from pathlib import Path
root=Path(__file__).resolve().parents[1]/'dotnet/resources/NeptuneEvo'
manager=(root/'Fractions/Manager.cs').read_text()
data=(root/'Fractions/Models/FractionData.cs').read_text(encoding='utf-8-sig')
for prop in ['Materials','Drugs','MedKits']:
    assert 'public override int '+prop in data, 'Raw faction counter: '+prop
    assert not __import__('re').search(r'\b(?:fractionData|stockFractionData)\.'+prop+r'\s*(?:\+\+|--|[+-]?=(?!=))',manager),prop+' direct writer'
save=manager[manager.index('public static async Task SaveFractions'):]
for p in ['Drugs','Mats','Medkits']:assert '.Set(f => f.'+p not in save,'Unsafe async resource snapshot '+p
assert 'Resources.TrySave' in save
assert 'Resources.IsQuiet' in manager
import re
for rel in ['Fractions/Manager.cs','Fractions/Army.cs','Fractions/Cityhall.cs','Fractions/Fbi.cs','Fractions/Ems.cs','Core/Commands.cs','Fractions/Configs.cs']:
    body=(root/rel).read_text(encoding='utf-8-sig')
    assert not re.search(r'\b(?:fractionData|stockFractionData)\.(?:Materials|Drugs|MedKits)\s*(?:\+\+|--|[+-]?=(?!=))',body),rel
    assert 'Resources.' in body,rel
assert 'Resources.Initialize' in (root/'Fractions/Configs.cs').read_text(encoding='utf-8-sig')
assert 'resources.TrySave' in manager and 'fractionData.Resources.TrySave' in manager
assert 'virtual int Materials' in (root/'Table/Models/TableData.cs').read_text(encoding='utf-8-sig')
assert 'Fraction resource requires its lease.' in data
assert 'stockFractionData.Resources.TryAcquire()' not in manager
assert 'Resources.TryAcquire()' in (root/'Core/FactionCargo.cs').read_text()
assert 'FractionResourceStore.Save' in (root/'Database/FactionCargoStore.cs').read_text()
grant=manager[manager.index('internal static int GrantWithResources'):manager.index('public static bool TreasuriesQuiet')]
assert 'InventoryAccess.IsBlocked(inventory)' in grant and '.GuardGrant(' in grant
state=(root/'Database/FractionResourceState.cs').read_text()
assert 'if(blocked()){Freeze();return -1;}' in state and 'int result=grant()' in state
for name in ['Manager','Army','Cityhall','Fbi','Ems']:
    assert 'Stocks.GrantWithResources(' in (root/'Fractions'/f'{name}.cs').read_text(encoding='utf-8-sig'),name
assert 'stockAction=="takemed"||stockAction=="putmed"' in (root/'Fractions/Ems.cs').read_text(encoding='utf-8-sig')
# Audit every direct member assignment; the only surviving runtime
# counters are explicitly different organization/Fabrication types.
for path in root.rglob('*.cs'):
    if path==root/'Fractions/Fabrication.cs' or 'Organizations' in path.relative_to(root).parts:continue
    text=path.read_text(encoding='utf-8-sig',errors='replace')
    assert not re.search(r'\.(?:Materials|Drugs|MedKits)\s*(?:\+\+|--|[+-]?=(?!=))',text),str(path)
print('Fraction resource state and persistence authority passed.')
