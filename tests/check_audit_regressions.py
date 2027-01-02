import pathlib, json, re, unittest
ROOT=pathlib.Path(__file__).resolve().parents[1]
SERVER=ROOT/'dotnet/resources/NeptuneEvo'
def read(p):return (ROOT/p).read_text(encoding='utf-8-sig')
class Regression(unittest.TestCase):
 def test_wedding_relations_and_fee_use_durable_writer(self):
  wedding=(SERVER/'Quests/Wedding.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('CompleteMarriage(' in wedding and 'CompleteDivorce(' in wedding and 'Wallet.Change(' not in wedding and 'RenameForWedding(' not in wedding)
  main=(SERVER/'Main.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('Wedding.ConfirmPayer(player,token)' in main and 'Wedding.ConfirmPartner(player,token)' in main and 'Wedding.CancelIntent' in main)
  save=(SERVER/'Character/Save/Repository.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('.Set(v => v.WeddingUUID' not in save and '.Set(v=>v.WeddingName' not in save)
  money=(SERVER/'Database/Models/Money.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('WeddingStore.Marry(' in money and 'WeddingStore.Divorce(' in money and 'FlushWalletSnapshot' in money)
  self.assertTrue('"Wedding:"+intent.Token' in wedding and '"Boda:"+intent.Token' in wedding and 'intent.Token!=token' in wedding)
  self.assertTrue("mp.events.callRemote('dialogCallback', canback, state)" in read('src_client/player/confirm.js'))

 def test_ordinary_shop_has_one_durable_sale(self):
  business=(SERVER/'Core/Businesses.cs').read_text(encoding='utf-8-sig').split('public static void Event_ShopCallback',1)[1].split('public static void OpenPetrolMenu',1)[0]
  self.assertTrue('PurchaseShopItem' in business and 'takeProd(' not in business and 'Wallet.Change' not in business and 'AddNewItem' not in business and 'BuyItemBusiness' not in business)
  chars=(SERVER/'Chars/Repository.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('ItemShopStore.Buy' in chars and 'InventoryBatchPlanner.TryAllocate' in chars and 'CommitShopSale<InventoryShopResult>' in chars)
  self.assertTrue('ItemId.Pickaxe2=>"1248"' in chars and 'ItemId.Bag=>"40_0_true"' in chars)
  self.assertTrue('var purchasedId=(ItemId)sale.Item.ItemId.Value' in business)


 def test_lottery_shop_uses_single_settlement(self):
  lottery=(SERVER/'MoneySystem/Lottery.cs').read_text(encoding='utf-8-sig').split('public static bool? Purchase',1)
  self.assertTrue(len(lottery)==2)
  purchase=lottery[1].split('public static void Draw',1)[0]
  self.assertTrue('LotteryShopStore.Buy' in purchase and 'CommitShopSale' in purchase and 'takeProd(' not in purchase and 'BuyLotteryTicket' not in purchase)
  business=(SERVER/'Core/Businesses.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('SimpleShopQuotes' in business and 'Lottery.Purchase(player,biz,index' in business)

 def test_sim_shop_has_one_durable_sale(self):
  shop=(SERVER/'Core/Businesses.cs').read_text(encoding='utf-8-sig').split('public static void Event_ShopCallback',1)[1].split('if (prod.Name == "Лотерейный билет")',1)[0]
  self.assertTrue('PurchaseShopSim' in shop and 'takeProd(' not in shop and 'Wallet.Change' not in shop and 'AddNewItem' not in shop)
  chars=(SERVER/'Chars/Repository.cs').read_text(encoding='utf-8-sig').split('public static bool? PurchaseShopSim',1)[1].split('public static bool SwapHeldPlate',1)[0]
  self.assertTrue('SimShopStore.Buy' in chars and 'Items.CommitBatch' in chars and 'PublishBatchSlot' in chars)
  self.assertTrue(chars.index('SimShopStore.Buy')<chars.index('PublishBatchSlot'))
  money=(SERVER/'Database/Models/Money.cs').read_text(encoding='utf-8-sig').split('public static T CommitShopSale<T>',1)[1].split('public static bool? CommitPlateExchange',1)[0]
  self.assertTrue('FlushWalletSnapshot' in money and 'character.Money=result.Cash' in money)
  business=(SERVER/'Core/Businesses.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('b.Products==LastSavedProducts' in business and 'sessionData.SimpleShopQuotes.Remove(index)' in business)
  self.assertTrue('biz.PublishShopSettlement' in chars and 'LastSavedProducts=sale.Products' in business)

 def test_plate_exchange_and_admin_use_durable_writer(self):
  chars=(SERVER/'Chars/Repository.cs').read_text(encoding='utf-8-sig').split('public static void ChangeAutoNumberConfirm',1)[1].split('public static void ChangeAutoNumberClear',1)[0]
  self.assertTrue('CommitPlateExchange' in chars and 'Wallet.Change' not in chars)
  self.assertTrue('PublishCommittedPlates' in chars and 'SaveNumber' not in chars)
  cmd=(SERVER/'Core/Commands.cs').read_text(encoding='utf-8-sig').split('public static void CMD_newVehicleNumber',1)[1].split('[Command',1)[0]
  self.assertTrue('AssignAdmin' in cmd and 'PublishCommittedPlates' in cmd and 'SaveNumber' not in cmd)
  money=(SERVER/'Database/Models/Money.cs').read_text(encoding='utf-8-sig').split('public static bool? CommitPlateExchange',1)[1].split('public static bool CommitTrade',1)[0]
  self.assertTrue('FlushWalletSnapshot' in money and 'PlateStore.SwapOwned' in money and 'character.Money-=' in money)
  core=(SERVER/'Core/Vehicle.cs').read_text(encoding='utf-8-sig')
  self.assertTrue('public static void SaveNumber(' not in core)

 def test_held_plate_swap_commits_before_cache(self):
  select=(SERVER/'Core/Selecting.cs').read_text(encoding='utf-8-sig')
  self.assertIn('Chars.Repository.SwapHeldPlate(player,vehicle)',select)
  self.assertNotIn('Item.Data = number;',select)
  chars=(SERVER/'Chars/Repository.cs').read_text(encoding='utf-8-sig').split('public static bool SwapHeldPlate',1)[1].split('public static bool ChangeSim',1)[0]
  self.assertLess(chars.index('Database.Models.Items.CommitBatch'),chars.index('PublishBatchSlot'))
  self.assertIn('PlateStore.SwapItem',chars)
  core=(SERVER/'Core/Vehicle.cs').read_text(encoding='utf-8-sig').split('public static Task SaveSql',1)[1].split('internal static bool CanPublishPlates',1)[0]
  self.assertNotIn('.Set(v => v.Number,',core)

 def test_plate_issuance_uses_database_reservation(self):
  store=(SERVER/'Database/PlateStore.cs').read_text()
  self.assertIn('PurchaseStore.LockIdentifier(db,272,number)',store)
  self.assertLess(store.index('BeginTransaction'),store.index('InsertWithInt32Identity'))
  self.assertLess(store.index('InsertWithInt32Identity'),store.index('tx.Commit'))
  core=(SERVER/'Core/Vehicle.cs').read_text()
  self.assertIn('PlateStore.Create(db,row,GenerateNumber)',core)
  self.assertNotIn('VehicleNumbers.Contains(number)',core)
  merger=(SERVER/'Accounts/Merger/Repository.cs').read_text()
  self.assertIn('PlateStore.Create(saveDB,importedVehicle,()=>null,preferred)',merger)
  self.assertIn('PlateStore.ImportItem(saveDB,imported,VehicleManager.GenerateNumber)',merger)
  self.assertIn('id==ItemId.SimCard||id==ItemId.VehicleNumber',(SERVER/'Chars/WarehouseCache.cs').read_text())

 def test_editor_guard_and_safe_name(self):
  src=read('dotnet/resources/NeptuneEvo/PedSystem/Repository.cs')
  handler=src.split('public void sesave(',1)[1].split('[Command',1)[0]
  self.assertIn('DeveloperAccess.CanUse(player)',handler)
  self.assertIn('SecurityRules.IsEditorName(saveName)',handler)
  self.assertNotIn('new StreamWriter($"',handler)
 def test_debug_commands_have_role_gate(self):
  for filename in ['Chars/Attachments.cs','PedSystem/Repository.cs','BattlePass/Repository.cs','Events/HeliCrash/Events.cs','Events/AirDrop/Repository.cs','Table/Tasks/Events.cs','Events/EverydayAward.cs','Functions/CommandsAccess.cs','Core/Animations.cs']:
   s=(SERVER/filename).read_text(encoding='utf-8-sig')
   self.assertNotRegex(s,r'if\s*\(Main\.ServerNumber != 0\)\s*return;',filename)
 def test_no_committed_db_password(self):
  conf=json.loads(read('settings/mainDB.json')); self.assertFalse(conf['Password'])
  self.assertIn('REGAL_DB_PASSWORD',read('dotnet/resources/NeptuneEvoSDK/Settings.cs'))
  self.assertIn('REGAL_REDIS_PASSWORD',read('dotnet/resources/NeptuneEvo/Utils/Redis/Repository.cs'))
 def test_password_hash_used_at_registration(self):
  self.assertIn('PasswordHash.Hash(pass_)',read('dotnet/resources/NeptuneEvo/Accounts/Registration/Repository.cs'))
  self.assertIn('PasswordHash.Hash(password)',read('dotnet/resources/NeptuneEvo/Accounts/Email/Registration/Repository.cs'))
 def test_password_verification_not_hash_comparison(self):
  s=read('dotnet/resources/NeptuneEvo/Accounts/Autorization/Repository.cs')
  self.assertIn('PasswordHash.Verify',s)
  self.assertNotIn('v.Password == password',s)
 def test_recovery_does_not_send_password_to_legacy_site(self):
  s=read('dotnet/resources/NeptuneEvo/Accounts/Recovery/Repository.cs')
  self.assertNotIn('HelperThread.AddUrl',s)
 def test_legacy_mail_confirmation_is_gone(self):
  for f in ['Registration/Repository.cs','Confirmation/Repository.cs']:
   s=read('dotnet/resources/NeptuneEvo/Accounts/Email/'+f)
   self.assertNotIn('HelperThread.AddUrl',s)
   self.assertNotIn('SiteUrl',s)
  self.assertNotIn('ConfirmEmailHandler',read('dotnet/resources/NeptuneEvo/Utils/Redis/Repository.cs'))
 def test_email_status_not_overwritten_by_account_save(self):
  s=read('dotnet/resources/NeptuneEvo/Accounts/Save/Repository.cs')
  self.assertNotIn('.Set(v => v.Email,',s)
  self.assertIn('EmailVerified = account.EmailVerified',read('dotnet/resources/NeptuneEvo/Accounts/Autorization/Repository.cs'))
 def test_reset_requires_new_password_and_verified_address(self):
  s=read('dotnet/resources/NeptuneEvo/Accounts/Recovery/Repository.cs')
  self.assertIn('x.EmailVerified',s)
  self.assertIn('PasswordHash.IsValidNewPassword(newPassword)',s)
  self.assertIn('EmailProofStore.Reset',s)
  self.assertNotIn('AutorizationAccount(',s)
  self.assertIn('x.EmailVerified && x.Password==expectedHash',read('dotnet/resources/NeptuneEvo/Database/EmailProofStore.cs'))
 def test_no_automatic_login_from_deterministic_session(self):
  s=read('dotnet/resources/NeptuneEvo/Players/Connect/Repository.cs')
  self.assertNotIn('AutorizationAccount(player, auntificationData.Login, auntificationData.Password)',s)
 def test_default_profile(self):
  self.assertEqual('REGAL RP',json.loads(read('conf.json'))['name'])
  cfg=json.loads(read('settings/serverSettings.json'));self.assertNotEqual(0,cfg['ServerId'])
  self.assertEqual('',cfg['SiteUrl'])
 def test_cef_imports(self):
  for p in ['bortovoi','weazelnews']:
   s=read('src_cef/src/views/fractions/'+p+'/index.svelte')
   self.assertIn('charFractionLVL',s);self.assertNotIn('$FractionLVL',s)
  s=read('src_cef/src/views/player/menu/elements/fractions/elements/main/elements/settings.svelte')
  self.assertNotIn("import { isFraction } from \"@/views/player/menu/elements/fractions/index.svelte\"",s)
 def test_atm_confirmation_consumes_pending_intent(self):
  s=read('dotnet/resources/NeptuneEvo/MoneySystem/Bank.cs').split('public static void AcceptTransfer',1)[1].split('[RemoteEvent',1)[0]
  self.assertIn('PendingAtmTransfer.Take',s);self.assertIn('if(!Bank.Transfer(player,quote))',s)
 def test_startup_has_fail_closed_readiness_gate(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  self.assertIn('if (!MySQL.Test())',main)
  self.assertIn('if (!Utils.Redis.Repository.Init())',main)
  self.assertIn('public static bool IsReady',main)
  self.assertIn('ResourceReady = true;',main)
  self.assertIn('if (!Main.IsReady)',read('dotnet/resources/NeptuneEvo/Players/Connect/Events.cs'))
 def test_queued_writes_not_cleared_before_db_commit(self):
  for filename in ['Money.cs','Items.cs','Bank.cs']:
   s=read('dotnet/resources/NeptuneEvo/Database/Models/'+filename)
   self.assertNotRegex(s,r'\.Clear\(\)',filename)
 def test_character_selection_has_bounds_and_request_gate(self):
  s=read('dotnet/resources/NeptuneEvo/Character/Load/Events.cs')
  self.assertIn('ValidCharacterSelection(uuid, spawnid)',s)
  self.assertIn('CharacterRequests.TryEnter',s)
 def test_selection_does_not_close_ui_before_acceptance(self):
  client=read('src_client/player/auth.js').split("gm.events.add('client:OnSelectCharacterv2'",1)[1]
  request,accepted=client.split("gm.events.add('client.character.selection.accepted'",1)
  self.assertNotIn('window.router.close()',request)
  self.assertIn('window.router.close()',accepted.split("gm.events.add(",1)[0])
  self.assertIn('client.character.selection.accepted',read('dotnet/resources/NeptuneEvo/Character/Load/Repository.cs'))
 def test_wallet_and_donation_have_one_online_writer(self):
  wallet=read('dotnet/resources/NeptuneEvo/MoneySystem/Wallet.cs')
  self.assertIn('BalanceRules.TryChange(characterData.Money',wallet)
  self.assertIn('AddMoneyUpdate(characterData.UUID, temp)',wallet)
  self.assertNotIn('.Set(v => v.Money, Convert.ToInt32(characterData.Money))',read('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs'))
  self.assertNotIn('.Set(v => v.Redbucks, accountData.RedBucks)',read('dotnet/resources/NeptuneEvo/Accounts/Save/Repository.cs'))
 def test_offline_admin_money_uses_guarded_delta(self):
  admin=read('dotnet/resources/NeptuneEvo/Core/Admin.cs').split('public static void OffGiveMoney',1)[1].split('public static void mutePlayer',1)[0]
  cmd=read('dotnet/resources/NeptuneEvo/Core/Commands.cs').split('public static void CMD_offredbaks',1)[1].split('[Command',1)[0]
  self.assertIn('OfflineBalances.ChangeWallet',admin)
  self.assertIn('OfflineBalances.ChangeDonate',cmd)
  self.assertNotIn('.Set(c => c.Money,',admin)
  self.assertNotIn('.Set(c => c.Redbucks,',cmd)
  self.assertGreater(admin.index('NotifyType.Success'),admin.index('if (!await'))
  self.assertGreater(cmd.index('NotifyType.Success'),cmd.index('if (!await'))
 def test_offline_gate_matches_authentication_and_save(self):
  s=read('dotnet/resources/NeptuneEvo/Database/OfflineBalances.cs')
  self.assertIn('CharacterRequests.TryEnter(uuid)',s)
  self.assertIn('LoginRequests.TryEnter(login)',s)
  self.assertIn('SavingAccounts.IsActive(login)',s)
  self.assertIn('Money.FlushWallet(db, uuid)',s)
  self.assertIn('Money.FlushDonate(db, login)',s)
 def test_exchange_uses_two_balance_commit(self):
  s=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs').split('[RemoteEvent("server.donate.change")]',1)[1].split('[RemoteEvent',1)[0]
  self.assertIn('BalanceRules.TryMultiply',s)
  self.assertIn('Money.Exchange(player,amount,totalamount)',s)
  self.assertNotIn('Wallet.Change(',s)
 def test_auction_rejects_expired_and_overflowing_bids(self):
  s=read('dotnet/resources/NeptuneEvo/Players/Phone/Auction/Repository.cs').split('public static void OnBet',1)[1]
  self.assertIn('lot.IsEnd || lot.Time <= DateTime.Now',s)
  self.assertIn('BalanceRules.TryAuctionCharge(price',s)
 def test_untrusted_sapper_outcome_cannot_pay(self):
  s=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs').split('[RemoteEvent("server.sapper.end")]',1)[1].split('[ServerEvent',1)[0]
  self.assertNotIn('UpdateData.RedBucks',s)
  self.assertNotIn('SappeCoef',s)
  self.assertIn('Money.Sapper(player,action,id,row,column,stake)',s)
  ui=read('src_cef/src/views/donate/sapper/index.svelte')
  self.assertNotIn('Math.random()',ui)
  self.assertNotIn('client.sapper.end',ui)
  self.assertIn('client.sapper.pick',ui)
 def test_compensation_does_not_grant_before_commit(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs').split('public static void Compensation(ExtPlayer player)',1)[1].split('private static void OnlineReward',1)[0]
  self.assertIn('Money.ClaimCompensation(player)',main)
  self.assertNotIn('.Set(bc => bc.Toggled, false)',main)
  self.assertNotIn('Wallet.Change(',main)
  self.assertNotIn('AddNewItemWarehouse(',main)
 def test_warehouse_grants_publish_persisted_id(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  s=repo.split('public static void AddNewItemWarehouse(ExtPlayer',1)[1].split('public static bool AddSqlItem',1)[0]
  self.assertNotIn('async void',s)
  self.assertIn('WarehouseCache.Grant(',s)
  cache=read('dotnet/resources/NeptuneEvo/Chars/WarehouseCache.cs')
  self.assertIn('lock(Gate(uuid))',cache)
  self.assertIn('WarehouseStore.Insert(',cache)
  self.assertIn('cache.TryAdd(',cache)
 def test_vip_and_slot_purchases_require_accepted_debit(self):
  src=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs')
  premium=src.split('public void BuyPremium',1)[1].split('[RemoteEvent',1)[0]
  slot=src.split('public void BuyChar(ExtPlayer player,int slotId)',1)[1].split('class DonateClothesData',1)[0]
  self.assertIn('Money.BuySubscription(',premium)
  self.assertIn('Money.BuyVip(',premium)
  self.assertNotIn('UpdateData.RedBucks(',premium)
  self.assertIn('slotId<0||slotId>=accountData.Chars.Count',slot)
  self.assertIn('Money.BuyCharacterSlot(',slot)
  self.assertNotIn('UpdateData.RedBucks(',slot)
 def test_lottery_uses_committed_tickets_and_durable_draw(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  self.assertIn('MoneySystem.Lottery.Draw()',main)
  shop=read('dotnet/resources/NeptuneEvo/Core/Businesses.cs')
  self.assertIn('Lottery.Purchase(player,biz,index',shop)
  self.assertNotIn('new LotteryPlayers',shop)
  rewards=read('dotnet/resources/NeptuneEvo/Database/RewardStore.cs')
  self.assertIn('PayoutStore.Enqueue(db,ownerKey',rewards)
  self.assertIn("AND NOT EXISTS (SELECT 1 FROM `lottery_players`)",read("database/migrations/20261228_system_payouts.sql"))
 def test_payout_worker_not_unused(self):
  s=read('dotnet/resources/NeptuneEvo/Database/Models/Money.cs')
  self.assertIn('await PayoutService.ProcessBatch()',s)
  self.assertIn('PayoutStore.SettleWallet(',s)
  self.assertIn('LotteryStore.ReserveTicket(',read('dotnet/resources/NeptuneEvo/Database/LotteryShopStore.cs'))
 def test_auction_uses_atomic_store_not_legacy_refunds(self):
  repo=read('dotnet/resources/NeptuneEvo/Players/Phone/Auction/Repository.cs')
  self.assertIn('AuctionStore.Create(',repo)
  self.assertIn('Bank.PlaceAuctionBid(',repo)
  self.assertIn('AuctionStore.Settle(',repo)
  self.assertNotIn('ReturnMoney(',repo)
  self.assertIn('SaveAuctions(ServerBD db)=>Task.CompletedTask',repo)
  store=read('dotnet/resources/NeptuneEvo/Database/AuctionStore.cs')
  self.assertIn('auction-refund:',store)
  self.assertIn('auction-sale:',store)
 def test_referral_uses_atomic_claims(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs').split('if (accountData.RefferalId != 0 && !accountData.RefPresentGet)',1)[1].split('public static void payDayTrigger',1)[0]
  self.assertIn('Money.ClaimReferral(player)',main)
  self.assertIn('Money.ClaimReferralOwner(player)',main)
  self.assertNotIn('accountData.RefPresentGet = true',main)
  self.assertNotIn('db.Refferals',main)
  self.assertNotIn('.Set(v => v.Refpresent',read('dotnet/resources/NeptuneEvo/Accounts/Save/Repository.cs'))
  phone=read('dotnet/resources/NeptuneEvo/Players/Phone/Messages/PromoCode/Repository.cs')
  self.assertIn('ReferralStore.Register(',phone)
  self.assertNotIn('new Refferals',phone)
 def test_inventory_drag_validates_server_context_and_persists_atomically(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  move=repo.split('public static void ItemsMoveStack(',1)[1].split('#region Одежда',1)[0]
  self.assertIn('InventoryAccess.CanMove(',move)
  self.assertIn('InventoryMoveStore.Move(',move)
  self.assertNotIn('AddSqlItem(',move)
  self.assertNotIn('_sItem.Count -= count',move)
  events=read('dotnet/resources/NeptuneEvo/Chars/Events.cs')
  self.assertIn('InventoryAccess.CanRead(',events)
  self.assertIn('InventoryAccess.CanDrop(',events)
 def test_inventory_grants_and_quick_transfer_use_committed_batch(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  self.assertNotIn('async void AddSqlItemThread',repo)
  grant=repo.split('public static int AddNewItem(',1)[1].split('public static void AddItemWarehouse(',1)[0]
  self.assertIn('CommitInventoryGrant(',grant)
  stack=repo.split('public static void ItemStack(',1)[1].split('public static void ItemsToput(',1)[0]
  self.assertIn('CommitQuickInventoryMove(',stack)
  self.assertNotIn('AddNewItem(',stack)
  self.assertNotIn('AddItem(player',stack)
  buy=repo.split('private static void ItemBuy(',1)[1].split('public static void ItemStack(',1)[0]
  self.assertNotIn('Wallet.Change(',buy)
  self.assertIn('CommitQuickInventoryMove(',buy)
 def test_trade_receipt_and_cancellation_use_atomic_store(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  confirm=repo.split('public static void ConfirmTrade(',1)[1].split('#endregion',1)[0]
  close=repo.split('public static void ItemsClose(',1)[1].split('public static void ItemsAllClose(',1)[0]
  self.assertIn('TradeStore.Settle(',confirm)
  self.assertNotIn('Wallet.Change(',confirm)
  self.assertNotIn('AddItem(',confirm)
  self.assertIn('CancelTrade(',close)
  self.assertNotIn('AddItem(',close)
  self.assertIn('TradeStore.RecoverAbandoned(',repo)
  events=read('dotnet/resources/NeptuneEvo/Chars/Events.cs')
  self.assertIn('ItemsTrade?.Id!=id',events)
  cef=read('src_cef/src/views/player/menu/elements/inventory/inventory.svelte')
  self.assertIn('id !== tradeInfo.Id',cef)
  self.assertIn('Number(tradeInfo.YourMoney) > 0',cef)
 def test_promo_and_subscription_use_atomic_source_state(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs').split('public static void CheckMyPromoCode(',1)[1].split('public static void payDayTrigger(',1)[0]
  self.assertIn('Money.ClaimPromo(',main)
  self.assertNotIn('accountData.PresentGet=true',main)
  self.assertNotIn('PayoutService.Enqueue(',main)
  phone=read('dotnet/resources/NeptuneEvo/Players/Phone/Messages/PromoCode/Repository.cs')
  self.assertIn('RewardStore.SelectPromo(',phone)
  self.assertNotIn('UsedTimes++',phone)
  donate=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs')
  reward=donate.split('public void RewardSubscribe(',1)[1].split('[RemoteEvent',1)[0]
  self.assertIn('Money.ClaimSubscription(',reward)
  self.assertNotIn('Wallet.Change(',reward)
  self.assertNotIn('AddNewItemWarehouse(',reward)
  save=read('dotnet/resources/NeptuneEvo/Accounts/Save/Repository.cs')
  self.assertNotIn('.Set(v => v.Present,',save)
  self.assertNotIn('.Set(v => v.SubscribeTime,',save)
 def test_paid_slots_and_items_use_source_coupled_purchase(self):
  donate=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs')
  slot=donate.split('public void BuyChar(ExtPlayer player,int slotId)',1)[1].split('class DonateClothesData',1)[0]
  self.assertIn('Money.BuyCharacterSlot(',slot)
  self.assertNotIn('UpdateData.RedBucks(',slot)
  clothes=donate.split('public void BuyClothes(',1)[1].split('private List<List<object>>',1)[0]
  self.assertIn('Money.BuyInventoryItem(',clothes)
  self.assertNotIn('AddNewItem(',clothes)
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  cases=repo.split('public static void RouletteBuyCase(',1)[1].split('public static void RouletteOpenCase(',1)[0]
  self.assertIn('Money.BuyInventoryItem(',cases)
  self.assertIn('count>100',cases)
  self.assertNotIn('RouletteUpdateWallet(',cases)
 def test_packages_commit_before_cache_publication(self):
  donate=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs').split('public void BuySet(',1)[1].split('[RemoteEvent',1)[0]
  self.assertIn('Money.BuyPackage(',donate)
  for legacy in ('AddNewItem(', 'Wallet.Change(', 'UpdatePrice(', 'VehicleManager.Create(', 'UpdateData.Exp('):
   self.assertNotIn(legacy,donate)
  save=read('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs')
  self.assertIn('PurchaseProgressUncertain',save)
  pay=read('dotnet/resources/NeptuneEvo/Database/Models/Money.cs')
  package=pay.split('public static PackageResult BuyPackage(',1)[1].split('public static PurchaseResult',1)[0]
  self.assertIn('PackageStore.Buy(',package)
  self.assertIn('PurchaseProgressUncertain=true',package)
  self.assertLess(package.index('PackageStore.Buy('),package.index('WarehouseCache.Publish('))
 def test_case_rewards_are_persisted_before_consumption_and_claim(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  open_case=repo.split('public static void RouletteOpenCase(',1)[1].split('public static List<RouletteData> RouletteCreate(',1)[0]
  self.assertIn('CaseRewardStore.Open(',open_case)
  self.assertNotIn('RemoveIndex(',open_case)
  confirm=repo.split('public static void RouletteConfirmCase(',1)[1].split('public static void UpdateVipStatus(',1)[0]
  self.assertIn('Money.ClaimCaseReward(',confirm)
  self.assertNotIn('RouletteUpdateWallet(',confirm)
  self.assertNotIn('AddNewItemWarehouse(',confirm)
  self.assertLess(confirm.index('Money.ClaimCaseReward('),confirm.index('.Done = true'))
 def test_case_client_confirmation_scoped_and_acknowledged(self):
  native=read('src_client/player/donatemenu.js')
  self.assertIn("'server.roullete.confirm', type, IndexList, round",native)
  self.assertIn('cef.roullete.claim',native)
  cef=read('src_cef/src/popups/roulette/popupprise.svelte')
  self.assertIn('cef.roullete.claim',cef)
  self.assertLess(cef.index('if (ok !== true) return;'),cef.index('item.Done = true;'))
  self.assertIn('RoundId',cef)
 def test_character_creation_and_paid_editor_use_durable_authority(self):
  create=read('dotnet/resources/NeptuneEvo/Character/Create/Repository.cs')
  self.assertIn('CreatorStore.Create(',create)
  self.assertNotIn('await Bank.Create(',create)
  custom=read('dotnet/resources/NeptuneEvo/Core/Customization.cs')
  event=custom.split('public void onCreateCharacter(',1)[1]
  self.assertIn('CompleteCreatorAppearance(',event)
  self.assertIn('TryCreatorInput(',event)
  self.assertIn('sessionData.CreatorData.Inside',event)
  donate=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs').split('public void BuyChar(ExtPlayer player, int id',1)[1].split('case 0:',1)[0]
  self.assertIn('BuyAppearanceEdit(',donate)
  self.assertNotIn('UpdateData.RedBucks(',donate)
 def test_creator_starter_allowlist_matches_cef(self):
  import re
  cef=read('src_cef/src/views/player/newauthentication/chars/create/elements/clothes/clothes.js')
  server=read('dotnet/resources/NeptuneEvo/Database/CreatorInputRules.cs')
  for gender,body in [('true',cef.split('true: {',1)[1].split('false: {',1)[0]),('false',cef.split('false: {',1)[1])]:
   for category,part in re.findall(r'(head|tops|legs|shoes): \[(.*?)\]',body,re.S):
    idx=['head','tops','legs','shoes'].index(category)
    expected=set(re.findall(r'drawable:\s*(-?\d+),\s*texture:\s*(-?\d+)',part))
    fragment=server.split('{('+gender+','+str(idx)+'),new HashSet<(int,int)>{',1)[1].split('}}',1)[0]
    self.assertEqual(expected,set(re.findall(r'\((-?\d+),(-?\d+)\)',fragment)))
  self.assertIn('initExistingCreator',read('src_cef/src/views/player/customization/index.svelte'))
 def test_rename_commits_identity_and_ownership_before_publish(self):
  donate=read('dotnet/resources/NeptuneEvo/Chars/Donate.cs').split('public void BuyChar(ExtPlayer player, int id',1)[1].split('case 2:',1)[0]
  self.assertIn('Change.Repository.RenamePaid(',donate)
  self.assertNotIn('UpdateData.RedBucks(',donate)
  rename=read('dotnet/resources/NeptuneEvo/Character/Change/Repository.cs')
  self.assertIn('RenameStore.Change(',rename)
  self.assertIn('Money.CommitRename(',rename)
  for legacy in ('SaveName(', 'VehicleManager.changeOwner(', 'Bank.changeHolder(', 'Friend.Repository.ClearFriends('):self.assertNotIn(legacy,rename)
  save=read('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs')
  self.assertNotIn('.Set(v => v.Firstname, characterData.FirstName)',save)
 def test_rename_admin_approval_scoped_to_uuids_and_confirmed_result(self):
  cmd=read('dotnet/resources/NeptuneEvo/Core/Commands.cs').split('private static void RenameAdmin(',1)[1].split('[Command',1)[0]
  self.assertIn('request.requesterUuid==admin.UUID',cmd)
  self.assertIn('request.targetUuid==targetUuid',cmd)
  self.assertIn('request.offline==offline',cmd)
  self.assertLess(cmd.index('if(!changed)'),cmd.index('Admin.ChangeNameQueue.Remove(oldName)'))
  self.assertLess(cmd.index('if(!changed)'),cmd.index('NotifyType.Success'))
  wedding=read('dotnet/resources/NeptuneEvo/Quests/Wedding.cs')
  self.assertIn('CompleteMarriage(',wedding)
  self.assertNotIn('RenameForWedding(',wedding)
 def test_creator_wardrobe_durable_and_not_destructive(self):
  custom=read('dotnet/resources/NeptuneEvo/Core/Customization.cs').split('public void onCreateCharacter(',1)[1]
  self.assertNotIn('RemoveAllClothes(',custom)
  self.assertIn('CompleteCreatorAppearance(',custom)
  store=read('dotnet/resources/NeptuneEvo/Database/CreatorStore.cs').split('public static bool Complete(',1)[1]
  self.assertIn('WardrobeStore.Apply(',store)
  self.assertLess(store.index('WardrobeStore.Apply('),store.index('tx.Commit()'))
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  self.assertNotIn('public static void RemoveAllClothes(',repo)
  self.assertIn('Database.Models.Items.CommitBatch(',repo.split('public static bool CompleteCreatorAppearance(',1)[1].split('private static int CommitInventoryGrant',1)[0])
 def test_wardrobe_equip_checks_and_mask_toggle(self):
  access=read('dotnet/resources/NeptuneEvo/Chars/InventoryAccess.cs')
  self.assertIn('s.CreatorData.Inside',access)
  self.assertIn('CanEquipClothing(player,item)',access)
  self.assertIn('maskToggle',access)
  weapons=read('dotnet/resources/NeptuneEvo/Core/WeaponRepository.cs').split('public static void RemoteEvent_changeWeapon(',1)[1].split('int isUseItem',1)[0]
  self.assertIn('ItemsMove(player,"fastSlots",4,"accessories",1)',weapons)
  self.assertNotIn('SetItemData(',weapons)
  meta=read('dotnet/resources/NeptuneEvo/Chars/Models/InventoryItemData.cs')
  self.assertIn('bool.TryParse(parts[2]',meta)
  self.assertNotIn('Convert.ToBoolean',meta)
 def test_auth_controls_are_keyboard_reachable_without_duplicate_global_shortcut(self):
  base='src_cef/src/views/player/newauthentication/'
  for name in ['start/index.svelte','chars/index.svelte','chars/buy/index.svelte','chars/spawn/spawn.svelte','chars/create/index.svelte','chars/selection.svelte']:
   source=read(base+name)
   # Real buttons are focusable and activate on Enter/Space without the role-button helper.
   self.assertRegex(source,r'<button[^>]*type="(?:button|submit)"',name)
   self.assertIn('onclick=',source,name)
   self.assertNotRegex(source,r'<button[^>]*tabindex="-1"',name)
   self.assertNotRegex(source,r'on:(click|keydown|keyup|mouseenter|mouseleave|submit)',name)
   if name in ['chars/buy/index.svelte','chars/spawn/spawn.svelte','chars/create/index.svelte','chars/selection.svelte']:
    self.assertIn('event.target.closest(',source,name)
    self.assertIn('button,[role=button]',source,name)
  for name in ['confirm/index.svelte','select/index.svelte']:
   source=read(base+name)
   self.assertIn('role="button"',source,name)
   self.assertIn('onkeydown={buttonKeyDown}',source,name)
   self.assertIn('onkeyup={buttonKeyUp}',source,name)
  helper=read('src_cef/src/api/keyboard-access.mjs')
  self.assertIn('event.stopPropagation()',helper)
  self.assertIn('pressed.delete(target)',helper)
  self.assertLess(helper.index('consume(event);',helper.index('export function buttonKeyUp')),helper.index('target.click();'))
 def test_game_menu_phone_and_radio_keyboard_controls(self):
  base='src_cef/src/views/player/'
  phone='hudevo/phonenew/components/'
  components={'clothesEditor/index.svelte':14,'hudevo/walkietalkie/index.svelte':20}
  # F2 renders a data-driven native button per accessible section, not eight
  # duplicated custom div controls. Native focus and the release handlers remain.
  menu=read(base+'menu/index.svelte')
  self.assertIn('{#each availablePages as page (page.id)}',menu)
  self.assertRegex(menu,r'<button[^>]*class="regal-character-nav"[^>]*type="button"')
  self.assertGreaterEqual(menu.count('on:keydown={buttonKeyDown} on:keyup={buttonKeyUp} on:click='),2)
  self.assertIn('aria-current={selectView === page.id',menu)
  self.assertIn('<Inventory visible={inventoryVisible}',menu)
  self.assertIn('{#if visible && !inventoryVisible}',menu)
  components.update({phone+name:count for name,count in {'calls/dial.svelte':13,'calls/call.svelte':3,'calls/callView.svelte':3,'calls/contacts.svelte':3,'gps/categories.svelte':2,'gps/index.svelte':4,'gps/item.svelte':3,'gps/list.svelte':3,'property/business/menu.svelte':7,'property/houses/menu.svelte':9,'settings/main.svelte':4,'settings/soundList.svelte':2,'settings/soundSms.svelte':2,'settings/wallpaper.svelte':2,'homebutton.svelte':1}.items()})
  for name,count in components.items():
   text=read(base+name)
   self.assertGreaterEqual(text.count('data-keyboard-control'),count,name)
   if name == phone+'gps/index.svelte':
    # Native buttons already supply role/focus. Require marker and release handlers on the same native control.
    controls=[tag.split('onclick=',1)[0] for tag in text.split('<button')[1:]]
    self.assertGreaterEqual(sum('type="button"' in tag and 'data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} ' in tag for tag in controls),count,name)
   elif name in [phone+'property/business/menu.svelte',phone+'property/houses/menu.svelte']:
    self.assertGreaterEqual(text.count('<button type="button" data-keyboard-control'),count,name)
   else:
    self.assertGreaterEqual(text.count('role="button" tabindex="0" data-keyboard-control'),count,name)
   self.assertGreaterEqual(text.count('onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick='),count,name+' activates on key release')
  property_host=read(base+phone+'property/index.svelte')
  self.assertRegex(property_host,r'<button type="button" data-keyboard-control aria-label="Назад к имуществу"[^>]*onkeydown=\{buttonKeyDown\} onkeyup=\{buttonKeyUp\}')
  # The new home screen renders native buttons from actual apps and dock arrays.
  home=read(base+phone+'mainmenu.svelte')
  self.assertIn('{#each apps as app (app.key)}',home)
  self.assertIn('{#each dock as app (app.key)}',home)
  self.assertEqual(home.count('class="regal-app-button"'),2)
  self.assertGreaterEqual(home.count('data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick='),2)
  for app in ("'call'","'messages'","'contacts'","'settings'","'camera'","'cars'"):
   self.assertIn(app,home)
  lock=read(base+phone+'lockscreen.svelte')
  self.assertIn('aria-label="Разблокировать телефон"',lock)
  self.assertGreaterEqual(lock.count('data-keyboard-control onkeydown={buttonKeyDown} onkeyup={buttonKeyUp} onclick='),2)
  self.assertIn('[data-keyboard-control]:focus-visible',read('src_cef/src/views/assets/css/style.css'))
 def test_character_card_actions_are_independent(self):
  base='src_cef/src/views/player/newauthentication/chars/list/'
  for file in ['createdByChar.svelte','toCreateChar.svelte']:
   source=read(base+file)
   outer=re.search(r'<article\b[^>]*\bclass="([^"]+)"[^>]*>',source)
   self.assertIsNotNone(outer,file)
   self.assertIn('regal-character-card',outer.group(1).split(),file)
   self.assertNotIn('onclick',outer.group(0),file)
   self.assertNotIn('role="button"',outer.group(0),file)
   button=re.search(r'<button\b[^>]*class="regal-character-card-main"[^>]*onclick=\{onSelectChar\}[^>]*>',source)
   self.assertIsNotNone(button,file)
   self.assertIn('type="button"',button.group(0),file)
   self.assertIn('aria-pressed={$selectIndex === charid}',button.group(0),file)
   if file == 'createdByChar.svelte':
    self.assertRegex(source,r'</button>\s*\{#if \$selectIndex === charid && charid <= 2\}\s*<div class="regal-character-card-detail regal-character-danger">')
   else:
    self.assertNotIn('regal-character-card-detail',source)
    self.assertNotIn('regal-character-delete',source)
    self.assertNotIn('client.char.delete',source)
  source=read(base+'createdByChar.svelte')
  self.assertIn('Подтвердите удаление',source)
  self.assertIn('event.stopPropagation()',source)
  self.assertIn('if ($selectIndex !== charid || charid > 2) return;',source)
  self.assertIn('executeClient("client.char.delete",charid)',source)
 def test_phone_contact_callbacks_and_native_switches(self):
  base='src_cef/src/views/player/hudevo/phonenew/components/'
  self.assertIn('onclick={onClosePopup}',read(base+'calls/addContact.svelte'))
  self.assertIn('onclick={onAddRequested}',read(base+'calls/selectContact.svelte'))
  for file in ['calls/contacts.svelte','calls/dial.svelte']:
   text=read(base+file)
   self.assertIn('<AddContact onClosePopup=',text)
   self.assertNotIn('<AddContact on:click=',text)
  recent=read(base+'calls/recent.svelte')
  self.assertIn('newphone__recent_element">',recent)
  self.assertIn('newphone__recent_call" role="button"',recent)
  self.assertIn('newphone__recent_info" role="button"',recent)
  settings=read(base+'settings/main.svelte')
  self.assertEqual(settings.count('type="checkbox" role="switch"'),3)
  self.assertIn('event.currentTarget.checked = isAir;',settings)
  self.assertIn('event.currentTarget.checked = forbesVisible;',settings)
 def test_inventory_context_and_trade_keyboard_scope(self):
  base='src_cef/src/views/player/menu/elements/inventory/'
  text=read(base+'inventory.svelte')
  self.assertIn('if (!visible || !tradeInfo.Active || !tradeInfo.Id || pendingTradeAction !== null || pendingMoveRequest !== null) return;',text)
  self.assertIn('moveProcessed && moveSeen === 3',text)
  self.assertNotRegex(text,r'\bsetItem\s*\(')
  self.assertIn('request !== pendingMoveRequest',text)
  self.assertIn('if (pendingTradeAction === 1) clearTradePending();',text)
  self.assertIn('if (pendingTradeAction === 2) clearTradePending();',text)
  self.assertIn('["ItemId", "SqlId", "Count", "Data", "Price", "use"].some',text)
  self.assertIn('ItemStack === 0 ? 1 : 0',text)
  self.assertIn('StackValue = Math.min(StackValue, MaxStakcItems)',text)
  self.assertIn('onOpenMenu={invOpacity === 0',text)
  slot=read(base+'slot.svelte')
  self.assertIn('item && item.ItemId != 0 && canOpenMenu',slot)
  self.assertIn('role="button" tabindex="0"',slot)
  self.assertIn('event.detail === 0',slot)
 def test_profile_property_projection_does_not_break_hud(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs').split('public static void PlayerStats(',1)[1].split('public static int GetTax(',1)[0]
  cmd=read('dotnet/resources/NeptuneEvo/Core/Commands.cs')
  self.assertIn('ProfilePropertyProjection.Append(',repo)
  self.assertIn('ProfilePropertyProjection.Append(',cmd)
  self.assertNotIn('BusinessManager.BizList[targetCharacterData.BizIDs[0]]',repo)
  self.assertLess(repo.index('ProfilePropertyProjection.Append('),repo.index('charData.Add(targetCharacterData.Licenses)'))
  projection=read('dotnet/resources/NeptuneEvo/Chars/ProfilePropertyProjection.cs')
  self.assertIn('new object[6]',projection)
  self.assertIn('new object[4]',projection)
  self.assertIn('b.Owner==characterName',projection)
  self.assertIn('GarageManager.GarageTypes.TryGetValue',projection)
  self.assertNotIn('(int)Bank.GetBalance',projection)
 def test_autoshop_sort_is_real_button_and_name_is_text(self):
  text=read('src_cef/src/views/business/autoshop/index.svelte')
  for key in ['price','speed','seat','boost']:
   self.assertRegex(text,r'<button type="button"[^>]+onclick=\{\(\) => sort \("'+key+r'"\)\}>')
  self.assertNotIn('{@html value.modelName}',text)
  self.assertIn('aria-label={colorNames[index]} aria-pressed={colorId === index}',text)
 def test_sim_changes_share_durable_identifier_transaction(self):
  repo=read('dotnet/resources/NeptuneEvo/Chars/Repository.cs')
  self.assertIn('SimStore.Install(',repo)
  self.assertIn('SimStore.Remove(',repo)
  self.assertNotIn('Players.Phone.Settings.Repository.OnAddSim(',repo)
  self.assertNotIn('.Set(v => v.Sim, characterData.Sim)',read('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs'))
  self.assertIn('PurchaseStore.LockIdentifier(db,grantItem,grantData)',read('dotnet/resources/NeptuneEvo/Database/InventoryBatchStore.cs'))
  self.assertIn('ConcurrentDictionary<int, byte>',read('dotnet/resources/NeptuneEvo/Players/Phone/Sim/Repository.cs'))
 def test_missing_business_ui_no_longer_opens(self):
  s=read('dotnet/resources/NeptuneEvo/Businesses/Repository.cs')
  self.assertNotIn('client.businessmanage.open',s)
  self.assertNotIn('2021-12-22',s)
 def test_logs_do_not_construct_dynamic_sql_routines(self):
  s=read('dotnet/resources/NeptuneEvo/Core/GameLog.cs')
  self.assertNotIn('CALL `addLogsData`',s)
  self.assertNotIn('CALL `updLogsData`',s)
  self.assertIn('LogStatement.ClientError',s)
  self.assertIn('CmdQueue.DrainAsync',s)
 def test_shutdown_refuses_undrained_write_queues(self):
  s=read('dotnet/resources/NeptuneEvo/Core/Admin.cs')
  restart=s.split('public static void stopServer(',1)[1].split('public static void saveCoords(',1)[0]
  self.assertIn('ShutdownDrain.WaitAsync',restart)
  self.assertIn('if (!drained)',restart)
  self.assertNotIn('Timers.StartOnce(1000 * 60, () => { Environment.Exit(0); }',restart)
 def test_history_and_messages_preserve_pending_records(self):
  for filename in ['Businesses/History/Repository.cs','Players/Phone/Messages/Repository.cs']:
   s=read('dotnet/resources/NeptuneEvo/'+filename)
   self.assertIn('RetryFifo<',s)
  self.assertNotIn('InsertHistoryList.Clear()',read('dotnet/resources/NeptuneEvo/Businesses/History/Repository.cs'))
  self.assertNotIn('InsertMessagesList.Clear()',read('dotnet/resources/NeptuneEvo/Players/Phone/Messages/Repository.cs'))
 def test_legacy_sessions_removed_and_token_rotated(self):
  server=read('dotnet/resources/NeptuneEvo/Players/Session/Repository.cs')
  self.assertNotIn('GetSha256(',server)
  self.assertNotIn('SaveSession(',server)
  auth=read('dotnet/resources/NeptuneEvo/Accounts/Autorization/Repository.cs')
  self.assertIn('RememberSessionStore.Rotate',auth)
  client=read('src_client/player/auth.js')
  self.assertIn('rememberStorage.resume(mp.storage',client)
  self.assertIn('server.session.resume',read('src_client/player/session-storage.ts'))
  self.assertNotIn('accountStore.accountSessionToken',client)
 def test_password_change_requires_current_password(self):
  commands=read('dotnet/resources/NeptuneEvo/Core/Commands.cs')
  self.assertIn('string current_password, string new_password',commands)
  self.assertIn('PasswordHash.Verify(currentPass, accountData.Password',read('dotnet/resources/NeptuneEvo/Accounts/NewPassword/Repository.cs'))
  self.assertNotIn('.Set(v => v.Password, accountData.Password)',read('dotnet/resources/NeptuneEvo/Accounts/Save/Repository.cs'))
 def test_business_seizure_and_foreclosure_share_durable_receipt(self):
  command=read('dotnet/resources/NeptuneEvo/Core/Commands.cs').split('public static void CMD_takeOffBusiness(',1)[1].split('[Command(',1)[0]
  payday=read('dotnet/resources/NeptuneEvo/Main.cs').split('if (!ServerSettings.IsBusinessTax) break;',1)[1].split('var houses =',1)[0]
  repo=read('dotnet/resources/NeptuneEvo/Core/Businesses.cs')
  self.assertIn('BusinessManager.ReleaseBusiness(biz)',command)
  self.assertIn('BusinessManager.CollectBusinessTax(biz',payday)
  for body in (command,payday):
   self.assertNotIn('Wallet.Change(',body)
   self.assertNotIn('.Set(c => c.Money,',body)
   self.assertNotIn('biz.ClearOwner()',body)
  self.assertIn('BusinessReleaseStore.Release(db',repo)
  self.assertIn('IsReleaseOwnershipBlocked',read('dotnet/resources/NeptuneEvo/Character/Save/Repository.cs'))
 def test_house_and_parking_foreclosure_use_durable_receipt(self):
  payday=read('dotnet/resources/NeptuneEvo/Main.cs').split('if (!ServerSettings.IsHouseTax) break;',1)[1].split('if (DateTime.Now.Hour == 0)',1)[0]
  house=read('dotnet/resources/NeptuneEvo/Houses/HouseManager.cs')
  garage=read('dotnet/resources/NeptuneEvo/Houses/GarageManager.cs')
  self.assertIn('HouseManager.CollectHouseTax(house',payday)
  for legacy in ('Wallet.Change(', 'Character.Save.Repository.AddMoney(', 'house.ClearOwner(', 'houseBalance.Balance -='):
   self.assertNotIn(legacy,payday)
  self.assertIn('HouseReleaseStore.Release(db',house)
  self.assertIn('ApplyCommittedRelease(garage',house)
  self.assertIn('ForeclosurePending',house)
  self.assertIn('if(ReleaseBlocked)return Task.CompletedTask;',garage)
 def test_government_house_sale_has_scoped_confirmation_and_durable_source(self):
  house=read('dotnet/resources/NeptuneEvo/Houses/HouseManager.cs')
  confirm=house.split('internal static void ConfirmGovernmentSale(',1)[1].split('catch(Exception',1)[0]
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  command=read('dotnet/resources/NeptuneEvo/Core/Commands.cs').split('public static void CMD_deleteHouseOwner(',1)[1].split('[Command(',1)[0]
  self.assertIn('SaleIntents.Take(character.UUID,token',confirm)
  self.assertIn('HouseReleaseMode.GovernmentSale,0,0,quote.Token,quote,player',confirm)
  self.assertIn('quote.Matches(uuid,owner,house.ID,house.Type,house.Price,account.VipLvl,house.OwnershipEpoch',house)
  self.assertIn('callback.StartsWith("HouseGov:"',main)
  self.assertNotIn('case "HOUSE_SELL_TOGOV":',main)
  self.assertNotIn('Wallet.Change(',confirm)
  self.assertNotIn('house.ClearOwner(',confirm)
  self.assertIn('HouseManager.RevokeHouseOwner(house)',command)
  self.assertNotIn('house.ClearOwner(',command)
 def test_business_government_sale_has_scoped_confirmation(self):
  repo=read('dotnet/resources/NeptuneEvo/Players/Phone/Property/Businesses/Repository.cs')
  confirm=repo.split('internal static void OnSellConfirm(',1)[1]
  core=read('dotnet/resources/NeptuneEvo/Core/Businesses.cs')
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  self.assertIn('SaleIntents.Take(character.UUID,token',confirm)
  self.assertIn('TryGetValue(quote.AssetId',confirm)
  self.assertIn('ReleaseBusiness(biz,quote:quote,expectedPlayer:player)',confirm)
  self.assertNotIn('SelectedBiz',confirm)
  self.assertNotIn('Wallet.Change(',confirm)
  self.assertNotIn('biz.ClearOwner(',confirm)
  self.assertIn('callback.StartsWith("BizGov:"',main)
  self.assertNotIn('case "BIZ_SELL_TOGOV":',main)
  self.assertIn('quote.Matches(uuid,owner,biz.ID,biz.Type,biz.SellPrice,account.VipLvl,biz.OwnershipEpoch',core)
  self.assertIn('if(owner!=value){owner=value;OwnershipEpoch++;}',core)
  self.assertIn('BusinessReleaseStore.SellToGovernment(db',core)
 def test_administrative_business_deletion_is_transactional(self):
  repo=read('dotnet/resources/NeptuneEvo/Core/Businesses.cs')
  release=repo.split('private static NeptuneEvo.Database.BusinessDeleteResult DeleteBusinessDurably(',1)[1].split('public static void sellBusinessCommand',1)[0]
  catalog=read('dotnet/resources/NeptuneEvo/Core/WeaponRepository.cs')
  self.assertIn('CommandsAccess.CanUseCmd(player,AdminCommands.Deletebusiness)',release)
  self.assertIn('BusinessDeleteStore.Delete(db,snapshot',release)
  self.assertIn('biz.IsDeleted=true;biz.IsAuction=true;biz.IsSave=false;',release)
  self.assertIn('ICollection<KeyValuePair<int,Business>>',release)
  self.assertNotIn('Wallet.Change(',release)
  self.assertNotIn('MySQL.Query(',release)
  self.assertNotIn('Split(',release)
  self.assertIn('if(IsDeleted||Players.Phone.Auction.Repository.IsAssetBlocked',repo)
  self.assertIn('lock(BusinessCatalogGate)',catalog)
  # Stage86B retires the old async business-serial creator entirely.
  # The same deletion/stale-reference guarantee is now enforced by the
  # exact virtual catalog purchase and its locked durable serial boundary.
  purchase=read('dotnet/resources/NeptuneEvo/Core/VirtualCatalogPurchase.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/VirtualCatalogStore.cs')
  delete=read('dotnet/resources/NeptuneEvo/Database/BusinessDeleteStore.cs')
  self.assertIn('!biz.IsDeleted&&!biz.IsAuction',purchase)
  self.assertIn('ReferenceEquals(actual,biz)',purchase)
  self.assertIn('!Monitor.TryEnter(WeaponRepository.BusinessCatalogGate)',purchase)
  self.assertIn('ReadSerialPlan(db,q.BizId,true)',store)
  self.assertIn('virtual_catalog_receipts WHERE published=0 AND biz_id=@biz',delete)
  self.assertIn('if(!isFraction)throw new InvalidOperationException',catalog)
  self.assertNotIn('UPDATE `weapons` SET `lastserial`',catalog)
  self.assertIn('int newBizId=System.Threading.Interlocked.Increment(ref lastBizID)',repo)
 def test_bulk_clear_uses_exact_offline_core_and_fails_closed(self):
  command=read('dotnet/resources/NeptuneEvo/Core/Commands.cs').split('public static void aclear(',1)[1].split('[Command(',1)[0]
  core=read('dotnet/resources/NeptuneEvo/Core/OfflineAdminClear.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/AdminClearCoreStore.cs')
  self.assertIn('OfflineAdminClear.TryClear(player,tuuid,targetName',command)
  for legacy in ('MySQL.Query(', 'biz.ClearOwner(', 'VehicleManager.Remove(', 'Chars.Repository.RemoveAll(', 'money + Convert.ToInt32'):
   self.assertNotIn(legacy,command)
  self.assertIn('LoginRequests.TryEnter(login)',core)
  self.assertIn('CharacterRequests.TryEnter(uuid)',core)
  self.assertIn('CommitOfflineClear(uuid,login',core)
  self.assertIn('AdminClearCoreStore.Clear(db,scope)',core)
  self.assertIn('db.GetTable<PayoutRow>().Any(r=>r.Uuid==s.Uuid&&!r.Settled)',store)
  self.assertNotIn('PayoutStore.Enqueue(',store)
  self.assertIn('db.Houses.Where(h=>h.Owner==s.Owner)',store)
  self.assertIn('AdminClearInventoryStore.ReadScope(db,s.Uuid,s.Houses,s.Vehicles)',store)
  self.assertIn('Core.OfflineAdminClear.IsBlocked(uuid)',read('dotnet/resources/NeptuneEvo/Character/Load/Events.cs'))
 def test_bulk_clear_extends_exact_transaction_to_residences_and_inventory(self):
  store=read('dotnet/resources/NeptuneEvo/Database/AdminClearCoreStore.cs')
  inventory=read('dotnet/resources/NeptuneEvo/Database/AdminClearInventoryStore.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/OfflineAdminClear.cs')
  furniture=read('dotnet/resources/NeptuneEvo/Houses/HouseFurniture.cs')
  worker=read('dotnet/resources/NeptuneEvo/Database/Models/Houses.cs')
  self.assertIn('HouseReleaseStore.ResetAssetWithinTransaction(db,h.Asset)',store)
  self.assertIn('AdminClearInventoryStore.DeleteWithinTransaction(db,inventoryScope.Rows)',store)
  self.assertIn('PurchaseStore.AcquireSimMutex(db,number)',inventory)
  self.assertIn('PurchaseStore.AcquirePlateMutex(db,plate)',inventory)
  self.assertIn('scope.Items=itemScope.Rows',core)
  self.assertIn('Database.Models.Items.CommitClear(scope.Items,itemScope.Locations',core)
  self.assertIn('FurnitureManager.HouseFurnitures[h.ID]=new Dictionary<int,HouseFurniture>()',core)
  self.assertIn('h.ApplyCommittedRelease(h.GetGarageData(),true)',core)
  self.assertNotIn('Chars.Repository.RemoveAll(',core)
  self.assertIn('lock(house)',furniture)
  self.assertNotIn('house.IsFurnitureSave = false;',worker)
 def test_bulk_clear_extends_exact_transaction_to_private_vehicles(self):
  store=read('dotnet/resources/NeptuneEvo/Database/AdminClearCoreStore.cs')
  vehicle=read('dotnet/resources/NeptuneEvo/Database/AdminClearVehicleStore.cs')
  inventory=read('dotnet/resources/NeptuneEvo/Database/AdminClearInventoryStore.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/OfflineAdminClear.cs')
  self.assertIn('AdminClearVehicleStore.LockScope(db,s)',store)
  self.assertIn('AdminClearVehicleStore.DeleteWithinTransaction(db,s)',store)
  self.assertIn('ReadExternalGarages(db,s.Vehicles,s.Houses)',vehicle)
  self.assertIn('CountPlateVehicles(db,plate)!=1',inventory)
  self.assertIn('VehicleManager.PlateCacheGate',core)
  self.assertIn('VehicleStreaming.DeleteVehicle(handle)',core)
  self.assertNotIn('VehicleManager.Remove(',core)
  garage=read('dotnet/resources/NeptuneEvo/Houses/GarageManager.cs').split('public void DelCarSlotMarker',1)[1].split('public int UpdateCarSlot',1)[0]
  self.assertNotIn('FirstOrDefault()',garage)
  self.assertIn('CarSlots.Where(cs=>cs.Value==autoId)',garage)
 def test_bulk_clear_extends_exact_transaction_to_fraction_membership(self):
  store=read('dotnet/resources/NeptuneEvo/Database/AdminClearCoreStore.cs')
  membership=read('dotnet/resources/NeptuneEvo/Database/FractionMembershipStore.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/OfflineAdminClear.cs')
  player=read('dotnet/resources/NeptuneEvo/Fractions/Player/Repository.cs')
  save=read('dotnet/resources/NeptuneEvo/Fractions/Models/FractionMemberData.cs')
  self.assertIn('FractionMembershipStore.LockExact(db,s.Uuid,s.Owner,s.Membership,true)',store)
  self.assertIn('FractionMembershipStore.DeleteLocked(db,s.Membership)',store)
  self.assertIn('r.Uuid==uuid||r.Name==name',membership)
  self.assertIn('PublishRemovedMembership(member)',core)
  self.assertIn('lock(Manager.MembershipGate)',player)
  self.assertIn('lock(Manager.MembershipGate)',save)
  self.assertNotIn('InsertAsync(new Fracranks',player)
  self.assertNotIn('.DeleteAsync()',player)
 def test_direct_vehicle_sale_uses_exact_opaque_intent_and_atomic_source(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/VehicleSale.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/VehicleSaleStore.cs')
  self.assertIn('callback.StartsWith("VehicleSale:",StringComparison.Ordinal)',main)
  legacy=main.split('case "BUY_CAR":',1)[1].split('case "REMOVE_SNUM":',1)[0]
  self.assertNotIn('Wallet.Change',legacy)
  self.assertIn('Intents.Take(character.UUID,token,DateTime.UtcNow)',core)
  self.assertIn('Money.CommitTrade',core)
  self.assertIn('VehicleSaleStore.Buy(db,scope',core)
  self.assertIn('WarehouseStore.Insert(db,s.Buyer,19,1,data,reserved)',store)
  self.assertIn('PurchaseStore.AcquirePlateMutex(db,plate)',store)
  self.assertIn('.Set(v=>v.Keynum,keynum)',store)
  self.assertNotIn('SaveHolder',core)
 def test_government_vehicle_sale_uses_exact_typed_commit(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  house=read('dotnet/resources/NeptuneEvo/Houses/HouseManager.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/VehicleGovSale.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/VehicleGovSaleStore.cs')
  items=read('dotnet/resources/NeptuneEvo/Database/Models/Items.cs')
  self.assertIn('Core.VehicleGovSale.Offer(player,number)',house)
  self.assertIn('callback.StartsWith("VehicleGov:",StringComparison.Ordinal)',main)
  self.assertIn('if(callback=="CAR_SELL_TOGOV")return;',main)
  self.assertNotIn('case "CAR_SELL_TOGOV":',main)
  self.assertIn('if(callback=="ORGCAR_SELL_TOGOV")return;',main)
  self.assertIn('ReferenceEquals(Session,session)',store)
  self.assertIn('PurchaseStore.AcquirePlateMutex',store)
  self.assertIn('AdminClearInventoryStore.ReadVehicleScope',store)
  self.assertIn('trunk.Rows.Length!=0',store)
  self.assertIn('ReadExternalGarages',store)
  self.assertLess(store.index('vehicle.Delete()'),store.index('PayoutStore.Enqueue'))
  self.assertLess(store.index('PayoutStore.Enqueue'),store.index('tx.Commit()'))
  self.assertIn('CommitGovernmentVehicleRelease',core)
  self.assertIn('Items.CommitClear',core)
  self.assertIn('extraLocation?.Invoke(p.Value.DataId)',items)
  self.assertIn('VehicleGovSaleStore.IsTrunkName',core)
  self.assertIn('MarketPriceGate',core)
  self.assertIn('NAPI.Pools.GetAllPlayers()',core)
  self.assertIn('ReferenceEquals(handle,committedHandle)',core)
  self.assertIn('InventoryAccess.Block(trunk)',core)
  self.assertIn('c.IsAlive&&!s.DeathData.InDeath&&!s.DeathData.IsDying&&!s.CuffedData.Cuffed',core)
  self.assertIn('ReferenceEquals(Main.GetPlayerByUUID(c.UUID),player)',core)
  self.assertIn('CharacterRequests.TryEnter(c.UUID)',core)
  self.assertIn('SavingAccounts.IsActive',core)
  self.assertIn('Monitor.TryEnter(Chars.Repository.InventoryDragGate)',core)
  self.assertIn('Monitor.TryEnter(VehicleManager.PlateCacheGate',core)
  self.assertIn('(c.Demorgan??0)>0',store)
  self.assertNotIn('Wallet.Change',core)
  self.assertNotIn('VehicleManager.Remove(',core)
  self.assertNotIn('Chars.Repository.ItemsAllClose(',core)
  self.assertIn('if(done!=null)InventoryAccess.Block(trunk)',core)

 def test_organization_government_vehicle_sale_exact_role_and_scope(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  manager=read('dotnet/resources/NeptuneEvo/Organizations/Manager.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/OrgVehicleGovSale.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/OrgVehicleGovSaleStore.cs')
  ticket=read('dotnet/resources/NeptuneEvo/Fractions/Ticket.cs')
  self.assertIn('callback.StartsWith("OrgVehicleGov:",StringComparison.Ordinal)',main)
  self.assertIn('if(callback=="ORGCAR_SELL_TOGOV")return;',main)
  self.assertNotIn('case "ORGCAR_SELL_TOGOV":',main)
  self.assertIn('OrgVehicleGovSale.Offer(player,number)',manager)
  self.assertIn('RankSnapshotMatches(org.Ranks,s.Ranks)',store)
  self.assertIn('JsonEqual(org.Departments,s.Departments)',store)
  self.assertIn('var members=db.Orgranks.Where(m=>m.Uuid==s.Uuid)',store)
  self.assertIn('members.Set(m=>m.Rank,m=>m.Rank).Update()!=1',store)
  self.assertIn('v.Organization==s.OrgId&&v.Number==s.Number',store)
  self.assertIn('cars.Set(v=>v.Model,v=>v.Model).Update()!=1',store)
  self.assertIn('PurchaseStore.AcquirePlateMutex',store)
  self.assertIn('EmptyTrunk(db,s.Number)',store)
  self.assertLess(store.index('cars.Delete()'),store.index('PayoutStore.Enqueue'))
  self.assertLess(store.index('PayoutStore.Enqueue'),store.index('tx.Commit()'))
  self.assertIn('HasPendingOrgTicket',ticket)
  self.assertIn('PendingOrgTickets.AddOrUpdate',ticket)
  self.assertIn('Monitor.TryEnter(Chars.Repository.InventoryDragGate)',core)
  self.assertIn('CharacterRequests.TryEnter(c.UUID)',core)
  self.assertIn('InventoryAccess.Block(trunk)',core)
  self.assertIn('ReferenceEquals(currentHandle,handle)',core)
  self.assertIn('org.Used[asset.garageId]=false;',core)
  self.assertNotIn('Wallet.Change',core)
  self.assertNotIn('ItemsAllClose(',core)

 def test_direct_business_sale_uses_receipt_and_committed_lists(self):
  main=read('dotnet/resources/NeptuneEvo/Main.cs')
  core=read('dotnet/resources/NeptuneEvo/Core/BusinessSale.cs')
  store=read('dotnet/resources/NeptuneEvo/Database/BusinessSaleStore.cs')
  self.assertIn('callback.StartsWith("BusinessSale:",StringComparison.Ordinal)',main)
  self.assertNotIn('BusinessManager.acceptBuyBusiness(player)',main)
  self.assertIn('PropertyDealKind.Business,character.UUID,token',core)
  self.assertIn('Money.CommitTrade',core)
  self.assertIn('BusinessSaleStore.Buy(db,scope',core)
  self.assertIn('from.BizIDs=result.SellerBusinesses;to.BizIDs=result.BuyerBusinesses',core)
  self.assertIn('db.Insert(new PropertySaleReceipt',store)
  self.assertIn('OwnsExactly(db,s.Seller',store)
  self.assertNotIn('Wallet.Change',core)
  self.assertNotIn('SaveBiz',core)
 def test_regal_client_uses_local_packaged_resources(self):
  self.assertIn("package://interface/index.html",read('src_client/utils/cef.js'))
  self.assertIn("package://interface/soundapi/index.html",read('src_client/synchronization/sounds.js'))
  self.assertIn("document.cloud = \"cloud/\"",read('client_packages/interface/regal-assets.js'))
  self.assertIn("cloud/manifest.js",read('src_cef/regal-html-plugin.js'))
  self.assertIn("scripts/build-client.cjs",read('scripts/verify-code.sh'))
  self.assertIn("REGAL_METADATA_WEBSITE_PASSWORD",read('dotnet/resources/NeptuneEvo/Database/WebSite/WebSiteStruct.tt'))
if __name__=='__main__':unittest.main()
