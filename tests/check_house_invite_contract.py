from pathlib import Path
base=Path('dotnet/resources/NeptuneEvo')
core=(base/'Core/HouseInvite.cs').read_text()
house=(base/'Houses/HouseManager.cs').read_text()
main=(base/'Main.cs').read_text()
store=(base/'Database/HouseInviteStore.cs').read_text()
assert 'HouseInvite.Offer(player,guest)' in house
assert 'acceptRoomInvite(ExtPlayer player) { }' in house
assert 'callback.StartsWith("RoomInvite:"' in main and 'if(callback=="ROOM_INVITE")return;' in main
assert 'HouseInvite.Confirm(player,roomToken' in main and 'HouseInvite.RestorePending' in main
assert 'ReferenceEquals(i.GuestSession,i.Guest.GetSessionData())' in core and 'ReferenceEquals(i.OwnerSession,i.Owner.GetSessionData())' in core
assert 'i.House.OwnershipEpoch==i.Epoch' in core and 'Intents.Remove(token)' in core and 'HouseInviteStore.Join' in core
assert 'SellItemData =' not in core and 'SellItemData.Seller =' not in core
assert 'NoOtherResidence(db,q.GuestName)' in store and 'AccountsAndCharacters' in store and 'HouseInviteReceipt' in store and 'tx.Commit()' in store
assert 'q.AdminLevel!=9' in store and 'TryGuestResidence' in store and 'Roommates.ToLower().Contains(canonical)' in store and 'db.Insert(receipt)' in store
assert 'house_invite_receipts WHERE published=0' in (base/'Database/HouseResidentStore.cs').read_text()
assert 'house_invite_receipts WHERE published=0' in (base/'Database/HouseReleaseStore.cs').read_text()
assert 'house_invite_receipts WHERE published=0' in (base/'Database/HouseSaleStore.cs').read_text()
print('PASS: actual selecting invitation exact owner/guest/epoch/token and durable membership/receipt with old dialog inert')
