"""Every audited fraction-money writer uses the shared treasury lease."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
src=root/'dotnet/resources/NeptuneEvo'
def read(rel): return (src/rel).read_text(encoding='utf-8-sig')
# No direct legacy assignments; virtual setter also rejects future unreviewed writes.
for p in src.rglob('*.cs'):
    text=p.read_text(encoding='utf-8-sig')
    assert not re.search(r'\b(?:fractionData|fraction|mafiaFractionData|fracData|foreachFractionData)\.Money\s*(?:\+=|-=|=(?!=)|\+\+|--)',text),p
config=read('Fractions/Configs.cs')
assert 'fractionData.Treasury.Initialize' in config
assert 'set=>throw new InvalidOperationException("Fraction money requires its treasury lease.")' in read('Fractions/Models/FractionData.cs')
manager=read('Fractions/Manager.cs')
save=manager[manager.index('public static async Task SaveFractions'):manager.index('[RemoteEvent("openWeaponStock")]')]
assert 'fractionData.Treasury.TrySave' in save
assert '.Set(f => f.Money' not in save
assert 'FractionTreasuryStore.Save(db,fractionId,baseline,current)' in save
rules=read('Database/FractionTreasuryState.cs')
assert 'f.Id==fractionId&&f.Money==baseline' in rules and 'lease.Freeze()' in rules
def ordered(rel,part,*markers):
    text=read(rel)
    start=text.index(part)
    at=start
    for marker in markers:
        at=text.index(marker,at)+len(marker)
assert 'if(callback=="mayor_take"||callback=="mayor_put")return;' in read('Main.cs')
ordered('Core/MayorTreasury.cs','internal static void DraftInput','Monitor.TryEnter(Bank.BalanceLock)','city.Treasury.TryAcquire','treasury.CanAdjust','Bank.PrepareMayorBalance','MayorTreasuryStore.Settle','Bank.PublishMayorBalance','treasury.PublishCommitted','MayorTreasuryStore.MarkPublished')
ordered('Database/MayorTreasuryStore.cs','public static MayorTreasuryStatus Settle','FuelBudgetStore.LockAuthority','bank.Where(m=>m.Balance==q.BankBefore)','FractionTreasuryStore.Save','db.Insert(r)')
ordered('Main.cs','if (!ServerSettings.IsBusinessTax) break;','cityTreasury','mafiaTreasury','CanAdjust','CollectBusinessTax','cityTreasury.Adjust')
ordered('Main.cs','if (!ServerSettings.IsHouseTax) break;','cityTreasury','CanAdjust','CollectHouseTax','cityTreasury.Adjust')
# The legacy bare callback is inert. Government fuel spends quota and CITY
# through the exact shared lease and one durable station transaction.
assert 'public static void fillCar(ExtPlayer player, int lvl){}' in read('Core/Businesses.cs')
ordered('Core/StationFuel.cs','private static void ConfirmGovernment','FuelBudget.TryAcquire','Treasury.TryAcquire','treasury.CanAdjust','GovernmentStationFuelStore.Buy','treasury.PublishCommitted','GovernmentStationFuelStore.MarkPublished')
ordered('Database/GovernmentStationFuelStore.cs','public static GovernmentStationFuelResult Buy','FuelBudgetStore.LockExpected','FractionTreasuryStore.Save','sale.Complete','db.Insert(receipt)')
ordered('Core/DrivingSchool.cs','var fraction = Fractions.Manager.GetFractionData','Treasury.TryAcquire','Wallet.Change','treasury.Adjust')
ordered('Fractions/Fabrication.cs','public static void RemoteEvent_alcoMenu','Treasury.TryAcquire','CanAdjust','Wallet.Change','treasury.Adjust')
ordered('Fractions/CrimeMissions.cs','int halfof=Convert.ToInt32(Main.GangCarDelivery','Treasury.TryAcquire','CanAdjust','Wallet.Change','treasury.Adjust','DeleteVehicle')
ordered('Fractions/CrimeMissions.cs','int halfof=Convert.ToInt32(Main.MafiaCarDelivery','Treasury.TryAcquire','CanAdjust','Wallet.Change','treasury.Adjust','DeleteVehicle')
ordered('Fractions/Gangs.cs','long cost=(long)amount*Main.DrugsPrice','Treasury.TryAcquire','CanAdjust','AddNewItem','treasury.Adjust')
ordered('Jobs/Bus.cs','if (characterData.Money >= Main.BusPay)','Treasury.TryAcquire','CanAdjust','Wallet.Change','treasury.Adjust')
ordered('Core/MedkitSale.cs','internal static void Confirm','Treasury.TryAcquire','CommitMedkitSale')
ordered('Database/Models/Money.cs','internal static MedkitSaleStatus CommitMedkitSale','treasury.CanAdjust','WriteGate.Wait','Items.CommitBatch','MedkitSaleStore.Settle','treasury.PublishCommitted')
ordered('Database/MedkitSaleStore.cs','bool SettleCash()','FractionTreasuryStore.Save','db.Insert(receipt)')
ordered('Fractions/Ems.cs','if(UpdateData.CanIChange(player,300,true)!=255)','Treasury.TryAcquire','CanAdjust','Wallet.Change','treasury.Adjust')
ordered('Core/TicketPayment.cs','internal static void Confirm','Treasury.TryAcquire','CommitTicketPayment')
ordered('Database/Models/Money.cs','internal static TicketPaymentStatus CommitTicketPayment','treasury.CanAdjust','WriteGate.Wait','TicketPaymentStore.Settle','treasury.PublishCommitted')
for name in ['giveGunLic','giveParamedicLic']:
    ordered('Fractions/FractionCommands.cs',f'public static void {name}','PaidLicenseSale.Offer')
ordered('Core/PaidLicenseSale.cs','internal static void Confirm','Treasury.TryAcquire','CommitPaidLicense')
ordered('Database/Models/Money.cs','internal static PaidLicenseStatus CommitPaidLicense','treasury.CanAdjust','WriteGate.Wait','PaidLicenseStore.Commit','treasury.PublishCommitted')
assert 'using var treasury=fractionData.Treasury.TryAcquire()' not in manager
assert 'if(sessionData.SelectData.SelectedStock=="money")return;' in manager
ordered('Core/FactionStockMoney.cs','internal static void DraftInput','Treasury.TryAcquire','CommitFactionStockMoney')
ordered('Database/Models/Money.cs','internal static StockMoneyStatus CommitFactionStockMoney','WriteGate.Wait','FlushWalletSnapshot','FactionStockMoneyStore.Settle','treasury.PublishCommitted','FactionStockMoneyStore.MarkPublished')
assert 'using(var treasury=fractionData.Treasury.TryAcquire())' in read('Core/Commands.cs')
assert 'treasury.Adjust(GangForPoint)' in read('Main.cs')
admin=read('Core/Admin.cs')
quiet=admin[admin.index('private static bool TrackedWritesQuiet'):admin.index('public static void stopServer(string Admin')]
assert 'Stocks.TreasuriesQuiet()' in quiet
assert 'Treasury.IsQuiet' in manager
assert 'Stocks.SavePendingTreasuries(db)' in admin[admin.index('public static void stopServer(string Admin'):]
print('Treasury authority, CAS, shutdown and audited writer gates contract passed.')
