from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
main=(base/'Main.cs').read_text(encoding='utf-8-sig')
repo=(base/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
events=(base/'Chars/Events.cs').read_text(encoding='utf-8-sig')
assert 'ConfirmTentOffer(player,callback,false' in main and 'ConfirmTentOffer(player,callback,true' in main
assert 'if(callback=="sell_tent")return;' in main and 'if(callback=="buy_tent")return;' in main
assert 'Repository.IssueTentOffer(player,ArrayName,Index,Value,true)' in events
assert '"TentBuy:"+quote.Token.ToString("N")' in repo and '"TentSell:"+quote.Token.ToString("N")' in repo
confirm=repo.split('internal static void ConfirmTentOffer(',1)[1].split('private static bool ListTentItem',1)[0]
assert 'lock(InventoryDragGate)' in confirm and 'q.Accepts(token,buy,s,c' in confirm and 'q.Matches(tent,seller' in confirm
assert 's.InventoryTentData=null' in confirm and 'ItemBuy(player,q.ArrayName,q.Index,q.Value,seller,q)' in confirm
assert 'QuoteCurrent()&&Database.Models.Items.CommitBatch' in repo and '()=>QuoteCurrent()&&NeptuneEvo.Database.InventoryBatchStore.Apply' in repo
assert 'Wallet.Format(checked(item.Price*count))' in repo
print('PASS: actual tent buy/list typed dialog and price, exact quote checked under inventory and durable commit gates')
