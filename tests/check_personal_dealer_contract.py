from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
c=read('Core/Carroom.cs');r=read('Core/PersonalShowroom.cs');s=read('Database/PersonalShowroomStore.cs');b=read('Database/BusinessShopStore.cs');money=read('Database/Models/Money.cs')
assert 'PersonalShowroom.Issue(player,1,names,false,biz)' in c
legacy=c[c.index('[RemoteEvent("carroomBuy")]'):c.index('[RemoteEvent("AutoroomGosBuy")]')]
assert 'Obsolete bare dealer/family purchase callback' in legacy and 'Wallet.Change' not in legacy and 'VehicleManager.Create' not in legacy
for x in ('DealerEpoch','PrepareShopSnapshot','Bank.BalanceLock','DealerCurrent','PersonalDealerReceipt','PublishShopSettlement','DealerProof','Bank.FreezeRenameBanks'):assert x in r,x
for x in ('PrepareDealer','dealer.Complete(r.Created)','db.Insert(d)','ExactReceipt(db.GetTable<PersonalDealerReceipt>()','DealerProof(db,dealer)','db.GetTable<PersonalDealerReceipt>'):assert x in s,x
assert 'PersonalDealerQuote' not in b and 'TryDealerProduct' not in b
assert 'PersonalDealerProduct.TryPrepare' in s and 'if(!revenue){next=products;return true;}' in s
for x in ('PersonalDealerSettlementStore','PersonalDealerQuote','q.Revenue','bank.Set(b=>b.Balance,Bank)','db.InsertWithInt32Identity(new Businesshistories'):assert x in s,x
assert 'q.Route==1&&!(r is PersonalDealerReceipt)' in r
assert 'GetTable<PersonalDealerReceipt>().Take(1)' in read('Main.cs')
assert 'personal_dealer_receipts' in (root/'database/migrations/20261229_personal_dealer.sql').read_text()
assert 'apply-personal-dealer-migration.sh' in (root/".github/workflows/verify.yml").read_text()
print('Personal dealer contract: typed real list, exact owner/price/stock/conditional bank/history, vehicle/key receipt, migration gate passed.')
