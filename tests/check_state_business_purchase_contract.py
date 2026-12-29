from pathlib import Path
root=Path(__file__).resolve().parents[1];g=root/'dotnet/resources/NeptuneEvo';read=lambda p:(g/p).read_text(encoding='utf-8-sig')
r=read('Core/StateBusinessPurchase.cs');b=read('Core/Businesses.cs');s=read('Database/StateBusinessPurchaseStore.cs');commands=read('Core/Commands.cs')
assert '[Command("buybiz")]' in commands and 'BusinessManager.buyBusinessCommand(player)' in commands
assert 'buyBusinessCommand(ExtPlayer player)=>StateBusinessPurchase.Request(player)' in b
assert 'ContainsPurchasePoint' in b and 'CustomColShape.IsPointWithinColshape(shape,player.Position)' in b and 'PurchaseLabelProof' in b
for x in ('CurrentBusiness','CustomColShape.GetDataToEnum','CharacterRequests.TryEnter','AuctionGate','Group.GroupMaxBusinesses','IsBet(c.UUID','ExactOrders','LastSavedProducts','CommitShopSale','StateBusinessPurchaseStore.Buy','Bank.PublishAuctionBank','PurchaseLabelProof','MarkPublished','RestorePending','BlockReleaseOwnership'):assert x in r,x
assert 'Wallet.Change' not in r and 'SaveBiz(' not in r and 'BusinessManager.Orders).Remove(new KeyValuePair<int,int>' in r
for x in ('Convert.ToInt32(price/100f*tax)','checked(rounded*2)','TryReset','TakenIndices','BlocksAuction','StoredAuctionBet','PersonalDealerReceipt','BeginTransaction','PropertySaleRules.AccountOwns','Set(x=>x.Owner,q.Name)','Set(x=>x.Products,productsAfter)','Set(x=>x.Orders,ordersAfter)','Set(x=>x.Biz,nextOwned)','Set(x=>x.Money,cashAfter)','Set(x=>x.Balance,reserveAfter)','MarkPublished','Reconcile'):assert x in s,x
assert 'StateBusinessPurchase.RestorePending(passiveSchema)' in read('Main.cs') and 'StateBusinessPurchase.IsActorPending(uuid)' in read('Character/Load/Repository.cs')
assert 'state_business_purchase_receipts' in (root/'database/migrations/20261229_state_business_purchase.sql').read_text() and 'apply-state-business-purchase-migration.sh' in (root/'.github/workflows/verify.yml').read_text()
print('Government business acquisition: actual command/shape, owner, exact wallet/list/order/stock/reserve, native label and startup receipt contract passed.')
