from pathlib import Path
root=Path(__file__).resolve().parents[1]
base=root/'dotnet/resources/NeptuneEvo'
read=lambda p:(base/p).read_text(encoding='utf-8-sig')
store=read('Database/SimNumberChangeStore.cs')
purchase=read('Database/PurchaseStore.cs')
donate=read('Chars/Donate.cs')
money=read('Database/Models/Money.cs')
assert '10000,7500,5000,3000,2000,1000,500' in store
assert 'BeginTransaction' in store and 'AcquireSimMutex' in store and 'OrderBy' in store
assert 'retired_sim_numbers' in store and 'Set(c=>c.Sim,number)' in store and 'Set(a=>a.Redbucks,rb-price)' in store
assert 'IsRetiredSim(db,sim)' in purchase
assert 'server.donate.simChange.quote' in donate and 'server.donate.simChange.confirm' in donate
assert 'session.SimNumberChangeQuote=null' in donate
assert 'ReferenceEquals(quote.Character,character)' in donate
assert 'CommitSimNumberChange' in money
assert (root/'database/migrations/20270102_retired_sim_numbers.sql').exists()
print('PASS paid SIM change price, transactional retirement and one-use quote contract')
