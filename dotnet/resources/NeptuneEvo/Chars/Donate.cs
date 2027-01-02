using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Accounts;

using NeptuneEvo.Players.Models;

using NeptuneEvo.Players;

using NeptuneEvo.Character.Models;

using NeptuneEvo.Character;

using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;

using NeptuneEvo.MoneySystem;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GTANetworkMethods;
using Localization;
using NeptuneEvo.Functions;
using NeptuneEvo.Players.Phone.Messages.Models;

namespace NeptuneEvo.Chars
{
    class Donate : Script
    {
        private static readonly nLog Log = new nLog("Chars.Donate");

        public static string SetUnique(string Unique)
        {
            if (Unique == null || Unique.Split('_').Length < 2)
            {
                Random rand = new Random();
                string category = "packages";
                int index = rand.Next(0, 10);
                /*if (rand.Next(0, 100) > 50)
                {
                    category = "cases";
                    index = rand.Next(3, 9);
                }*/
                
                
                category = "cases";
                index = rand.Next(3, 9);

                Unique = $"{category}_{index}_0";
            }

            return Unique;
        }

        public static int GetPrice(string Unique,string category,int index,int price)
            =>NeptuneEvo.Database.PurchaseStore.TryPrice(Unique,category,index,price,out int calculated,out _)?calculated:price;

        public static bool UpdatePrice(ExtPlayer player,string category,int index,int price)
            =>price<0&&price!=int.MinValue&&NeptuneEvo.Database.Models.Money.CommitDiscountDebit(player,category,index,-price);

        public static DonatePremiumData[] DonatesPremiumData = {
            new DonatePremiumData
            {
                Price = 15000,
                GiveRb = 150,
                GiveMoney = 20000
            },
            new DonatePremiumData
            {
                Price = 1500,
                GiveRb = 0,
                GiveMoney = 50
            },
            new DonatePremiumData
            {
                Price = 3500,
                GiveRb = 0,
                GiveMoney = 70
            },
            new DonatePremiumData
            {
                Price = 5000,
                GiveRb = 0,
                GiveMoney = 110
            },
            new DonatePremiumData
            {
                Price = 10000,
                GiveRb = 0,
                GiveMoney = 200
            },
        };

        public static int AddPayment(int id)
        {
            if (id == 0 || id >= DonatesPremiumData.Length)
                return 0;

            return DonatesPremiumData[id].GiveMoney;
        }

        [RemoteEvent("server.donate.buy.premium")]
        public void BuyPremium(ExtPlayer player,int id)
        {
            try
            {
                if(!player.IsCharacterData()||id<0||id>4||id>=DonatesPremiumData.Length)return;
                var account=player.GetAccountData();if(account==null)return;
                var config=DonatesPremiumData[id];
                if(account.RedBucks<config.Price)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NetRB),3000);return;
                }
                var result=id==0?NeptuneEvo.Database.Models.Money.BuySubscription(player,config.Price,config.GiveMoney,config.GiveRb):
                    NeptuneEvo.Database.Models.Money.BuyVip(player,config.Price,id);
                if(result?.Status==NeptuneEvo.Database.RewardStatus.Active)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,id==0?DataName.SubAlreadyBuy:DataName.AlreadyBoughtVIP),3000);return;
                }
                if(result?.Status!=NeptuneEvo.Database.RewardStatus.Applied)
                {
                    Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Покупка не подтверждена. Проверьте баланс и повторите позже.",4000);return;
                }
                if(id==0)
                {
                    Trigger.ClientEvent(player,"client.accountStore.Subscribe",result.SubscribeTime.ToString("s"),true);
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.YouBoughtSub),3000);
                    if(result.Items.Count>0)Notify.Send(player,NotifyType.Info,NotifyPosition.BottomCenter,"Бонус подписки начислен. Кейс доставлен на склад посылок.",4000);
                }
                else
                {
                    var messages=new[]{DataName.BuySilverVIP,DataName.BuyGoldVIP,DataName.BuyPlatinumVIP,DataName.BuyDiamondVIP};
                    Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,messages[id-1]),3000);
                }
            }
            catch(Exception e){Log.Write($"BuyPremium failed: {e.GetType().Name}",nLog.Type.Error);}
        }

        [RemoteEvent("server.donate.reward")]
        public void RewardSubscribe(ExtPlayer player)
        {
            try
            {
                if(!player.IsCharacterData()) return;
                var config=DonatesPremiumData[0];
                var result=NeptuneEvo.Database.Models.Money.ClaimSubscription(player,config.GiveMoney,config.GiveRb);
                if(result?.Status==NeptuneEvo.Database.RewardStatus.Expired)
                {
                    Trigger.ClientEvent(player,"client.accountStore.Subscribe",false);
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NoSubscription),3000);return;
                }
                if(result?.Status==NeptuneEvo.Database.RewardStatus.NotDue)
                {
                    Trigger.ClientEvent(player,"client.accountStore.Subscribe",result.SubscribeTime.ToString("s"),true);
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.Only24hPrize),3000);return;
                }
                if(result?.Status!=NeptuneEvo.Database.RewardStatus.Applied)
                {
                    Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Не удалось начислить награду. Повторите позже.",3000);return;
                }
                Trigger.ClientEvent(player,"client.accountStore.Subscribe",result.SubscribeTime.ToString("s"),true);
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Бонус подписки начислен. Кейс доставлен на склад посылок.",4000);
            }
            catch(Exception e){Log.Write($"RewardSubscribe failed: {e.GetType().Name}",nLog.Type.Error);}
        }

        // F2 receives the same authoritative catalog, bound to its exact character/request.
        [RemoteEvent("server.donate.f2.load")]
        public void LoadF2Catalog(ExtPlayer player, int request, int actor)
        {
            if(player==null||!player.Exists||request<=0||actor<=0)return;
            try
            {
                var session=player.GetSessionData();var account=player.GetAccountData();var character=player.GetCharacterData();
                if(session==null||account==null||character==null||character.UUID!=actor||!session.IsConnect||!session.LoggedIn||!character.IsSpawned||
                    !ReferenceEquals(Main.GetPlayerByUUID(actor),player)||!session.StoreF2Requests.TryStart(Environment.TickCount64,out _))
                {Trigger.ClientEvent(player,"client.donate.f2.error",request);return;}
                lock(Character.Change.Repository.Gate)
                {
                    if(!player.Exists||!ReferenceEquals(player.GetSessionData(),session)||!ReferenceEquals(player.GetAccountData(),account)||
                        !ReferenceEquals(player.GetCharacterData(),character)||character.UUID!=actor||!session.IsConnect||!session.LoggedIn||
                        !character.IsSpawned||!ReferenceEquals(Main.GetPlayerByUUID(actor),player))
                    {if(player.Exists)Trigger.ClientEvent(player,"client.donate.f2.error",request);return;}
                    // Preserve existing case IDs and expose actual item identity for packaged inventory art.
                    var cases=Repository.RouletteCasesData.Select((row,index)=>new List<object>{
                        index,row.Price,row.Image,row.Name,row.Desc,
                        row.RouletteItemsData.Select(item=>new List<object>{
                            $"{item.Name} | {item.Desc}",item.Image,item.Color,(int)item.ItemId,item.ItemData}).ToList(),
                        (int)row.ItemId}).ToList();
                    Trigger.ClientEvent(player,"client.donate.f2.init",request,actor,
                        JsonConvert.SerializeObject(DonatesPremiumData),JsonConvert.SerializeObject(Main.DonatePack.PriceRB),
                        JsonConvert.SerializeObject(Main.DonatePack.List),Chars.Repository.RoulleteCategoryListJson,
                        JsonConvert.SerializeObject(cases));
                }
            }
            catch(Exception e){Log.Write($"LoadF2Catalog Exception: {e.GetType().Name}");if(player.Exists)Trigger.ClientEvent(player,"client.donate.f2.error",request);}
        }

        [RemoteEvent("server.donate.load")]
        public void LoadPack(ExtPlayer player)
        {
            if (!player.IsCharacterData()) return;
            
            Trigger.ClientEvent(player, "client.donate.init", 
                JsonConvert.SerializeObject(DonatesPremiumData), 
                JsonConvert.SerializeObject(Main.DonatePack.PriceRB), JsonConvert.SerializeObject(Main.DonatePack.List),
                Chars.Repository.RoulleteCategoryListJson, JsonConvert.SerializeObject(Repository.RouletteCasesDataJson));
        }
        
        [RemoteEvent("server.donate.buy.set")]
        public void BuySet(ExtPlayer player,int id)
        {
            try
            {
                var account=player.GetAccountData();var character=player.GetCharacterData();
                if(account==null||character==null||id<0||id>10||id>=Main.DonatePack.PriceRB.Length||id>=Main.DonatePack.GiveMoney.Length)return;
                int price=Main.DonatePack.PriceRB[id],cash=Main.DonatePack.GiveMoney[id];
                if(price<=0||cash<0)return;
                if(account.RedBucks<GetPrice(account.Unique,"packages",id,price))
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NetRB),3000);return;
                }
                var result=NeptuneEvo.Database.Models.Money.BuyPackage(player,id,price,cash);
                if(result?.Unknown==true)
                {
                    Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Результат покупки неизвестен. Не повторяйте её, пока не проверите баланс и склад после восстановления сервера.",8000);return;
                }
                if(result?.Applied!=true)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Не удалось купить набор. Проверьте баланс, место в гараже и на складе.",5000);return;
                }
                if(!result.CachePublished)
                {
                    Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Набор оплачен и сохранён. Не покупайте его повторно. Для отображения наград требуется восстановление сервера.",8000);return;
                }
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Набор приобретён. Предметы и ключи доступны на складе.",5000);
            }
            catch(Exception e){Log.Write($"BuySet Exception: {e.GetType().Name}");}
        }
        [RemoteEvent("server.donate.buy.char")]
        public void BuyChar(ExtPlayer player, int id, string name)
        {
            try

            {

                var accountData = player.GetAccountData();

                if (accountData == null) 

                    return;



                var characterData = player.GetCharacterData();

                if (characterData == null) 

                    return;



                switch (id)

                {

                    case 1:
                        var sessionData=player.GetSessionData();
                        if(sessionData==null||!player.IsCharacterData()||sessionData.CreatorData.Inside)return;
                        if(sessionData.CuffedData.Cuffed||sessionData.DeathData.InDeath||characterData.DemorganTime!=0||characterData.ArrestTime!=0)
                        {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Редактор сейчас недоступен.",3000);return;}
                        var edit=NeptuneEvo.Database.Models.Money.BuyAppearanceEdit(player,1000);
                        if(edit?.Pending!=true)
                        {Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,edit?.Unknown==true?"Результат оплаты неизвестен. Перезайдите для проверки.":"Редактор не приобретён. Проверьте баланс.",4000);return;}
                        Character.Friend.Repository.ClearFriends(player,player.Name);
                        Customization.SendToCreator(player,1);
                        break;

                    case 0:
                        if(!NeptuneEvo.Database.RenameStore.ValidName(name))
                        {Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Некорректное имя персонажа",3000);return;}
                        if(accountData.RedBucks<800){Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.NetRB),3000);return;}
                        string oldName=player.Name;
                        if(!Character.Change.Repository.RenamePaid(player,name))
                        {Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Смена имени не подтверждена. Проверьте баланс и имя перед повторной попыткой.",4000);return;}
                        Admin.AdminsLog(1,LangFunc.GetText(LangType.Ru,DataName.ChangeNameAdmins,oldName,player.Value,name),1);
                        Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,Character.Change.Repository.IsBlocked(characterData.UUID)?"Имя сохранено. Для отображения потребуется восстановление сервера.":"Имя сохранено",4000);
                        break;

                    case 2:

                        if (characterData.Warns <= 0)

                        {

                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Nowarn), 3000);

                            return;

                        }

                        if (accountData.RedBucks < 1000)

                        {

                            Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);

                            return;

                        }

                        if(NeptuneEvo.Database.Models.Money.BuyWarnRemoval(player,1000)?.Applied!=true)
                        {
                            Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Снятие предупреждения не подтверждено. Повторите позже.",3000);return;
                        }

                        //Repository.PlayerStats(player);

                        Notify.Send(player, NotifyType.Success, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.SucUnwarn), 3000);

                        break;

                    default:

                        // Not supposed to end up here. 
                        break;

                }

            }

            catch (Exception e)

            {

                Log.Write($"BuyChar Exception: {e.ToString()}");

            }       
        }
        [RemoteEvent("server.donate.change")]
        public void Change(ExtPlayer player, int amount)
        {
            try

            {

                if (!player.IsCharacterData()) return;

                var accountData = player.GetAccountData();

                if (accountData == null) return;

                if (amount <= 0)

                {

                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.Amount1OrMore), 3000);

                    return;

                }

                if (accountData.RedBucks < amount)

                {

                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);

                    return;

                }

                if (!BalanceRules.TryMultiply(amount,Convert.ToInt32(10 * Main.DonateSettings.Convert),out var totalamount) ||
                    !NeptuneEvo.Database.Models.Money.Exchange(player,amount,totalamount))
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Обмен отклонён: проверьте сумму и баланс.",3000);
                    return;
                }
                GameLog.AccountLog(accountData.Login,accountData.HWID,accountData.IP,accountData.SocialClub,$"Обмен {amount} RB на {totalamount}$");
                Players.Phone.Messages.Repository.AddSystemMessage(player,(int)DefaultNumber.RegalRP,LangFunc.GetText(LangType.Ru,DataName.SucConvertRbToMoney,amount,totalamount),DateTime.Now);

            }

            catch (Exception e)

            {

                Log.Write($"Change Exception: {e.ToString()}");

            }
        }
        [RemoteEvent("server.buySlots")]
        public void BuyChar(ExtPlayer player,int slotId)
        {
            try
            {
                var accountData=player.GetAccountData();
                if(accountData==null||slotId<0||slotId>=accountData.Chars.Count||(!Main.ServerSettings.IsMerger&&slotId>=3))return;
                if(accountData.Chars[slotId]!=-2)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,LangFunc.GetText(LangType.Ru,DataName.Already3Slot),3000);return;
                }
                var result=NeptuneEvo.Database.Models.Money.BuyCharacterSlot(player,slotId,1000);
                if(result?.Applied!=true)
                {
                    Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Покупка слота не подтверждена. Проверьте баланс.",3000);return;
                }
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,
                    LangFunc.GetText(LangType.Ru,result.VipRank<=3?DataName.PlatinumVIP30d:DataName.PlattoVip7d),3000);
                Trigger.ClientEvent(player,"unlockSlot",slotId);
            }
            catch(Exception e){Log.Write($"BuySlot failed: {e.GetType().Name}",nLog.Type.Error);}
        }

        class DonateClothesData
        {
            public int PriceRB { get; set; } = 0;
            public ItemId ItemId { get; set; } = ItemId.Debug;
            public string Data { get; set; } = "";
            public DonateClothesData(int PriceRB, ItemId ItemId, string Data)
            {
                this.PriceRB = PriceRB;
                this.ItemId = ItemId;
                this.Data = Data;
            }
        }
        private static IReadOnlyDictionary<int, DonateClothesData> DonateClothesList = new Dictionary<int, DonateClothesData>()
        {
            {0, new DonateClothesData(30000, ItemId.Mask, "127_0_True")},
            {1, new DonateClothesData(1000, ItemId.Mask, "182_0_True")},
            {2, new DonateClothesData(2000, ItemId.Mask, "183_0_True")},
            {3, new DonateClothesData(35000, ItemId.Mask, "190_0_True")},
            {4, new DonateClothesData(10000, ItemId.Glasses, "30_0_True")},
            {5, new DonateClothesData(30000, ItemId.Hat, "91_0_True")},
            {6, new DonateClothesData(1500, ItemId.Hat, "149_0_True")},
            {7, new DonateClothesData(4200, ItemId.Hat, "153_0_True")},
            {8, new DonateClothesData(25000, ItemId.Leg, "77_0_True")},
            {9, new DonateClothesData(20000, ItemId.Leg, "85_0_True")},
            {10, new DonateClothesData(20000, ItemId.Leg, "106_4_True")},
            {11, new DonateClothesData(5000, ItemId.Leg, "132_0_True")},
            {12, new DonateClothesData(30000, ItemId.Leg, "138_0_True")},
            {13, new DonateClothesData(25000, ItemId.Feet, "55_0_True")},
            {14, new DonateClothesData(3000, ItemId.Feet, "67_4_True")},
            {15, new DonateClothesData(15000, ItemId.Top, "178_0_True")},
            {16, new DonateClothesData(10000, ItemId.Top, "201_0_True")},
            {17, new DonateClothesData(10000, ItemId.Top, "274_4_True")},
            {18, new DonateClothesData(30000, ItemId.Top, "362_0_True")},            
            {19, new DonateClothesData(5000, ItemId.Top, "381_2_True")},
            //
            {20, new DonateClothesData(1000, ItemId.Mask, "182_0_False")},
            {21, new DonateClothesData(2000, ItemId.Mask, "183_0_False")},
            {22, new DonateClothesData(35000, ItemId.Mask, "190_0_False")},
            {23, new DonateClothesData(10000, ItemId.Glasses, "32_0_False")},
            {24, new DonateClothesData(30000, ItemId.Hat, "90_0_False")},
            {25, new DonateClothesData(1500, ItemId.Hat, "148_0_False")},
            {26, new DonateClothesData(25000, ItemId.Leg, "79_0_False")},
            {27, new DonateClothesData(20000, ItemId.Leg, "88_0_False")},
            {28, new DonateClothesData(20000, ItemId.Leg, "113_5_False")},
            {29, new DonateClothesData(10000, ItemId.Feet, "58_0_False")},
            {30, new DonateClothesData(3000, ItemId.Feet, "70_0_False")},
            {31, new DonateClothesData(15000, ItemId.Top, "180_0_False")},
            {32, new DonateClothesData(10000, ItemId.Top, "203_0_False")},
            {33, new DonateClothesData(10000, ItemId.Top, "287_5_False")},
            {34, new DonateClothesData(2000, ItemId.Top, "372_0_False")},
            {35, new DonateClothesData(4000, ItemId.Top, "400_22_False")},
        };
        [RemoteEvent("server.donate.buy.clothes")]
        public void BuyClothes(ExtPlayer player, int id)
        {

            try

            {

                if (!DonateClothesList.ContainsKey(id)) return;

                DonateClothesData cData = DonateClothesList[id];



                var accountData = player.GetAccountData();

                if (accountData == null) return;

                if (accountData.RedBucks < cData.PriceRB)

                {

                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);

                    return;

                }

                var characterData = player.GetCharacterData();

                if (characterData == null) return;

                var result=NeptuneEvo.Database.Models.Money.BuyInventoryItem(player,cData.PriceRB,false,cData.ItemId,1,cData.Data);
                if(result?.Applied!=true)
                {
                    Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка не выполнена.",3000);return;
                }
                Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Покупка подтверждена. Одежда находится на складе посылок.",3000);

            }

            catch (Exception e)

            {

                Log.Write($"BuyClothes Exception: {e.ToString()}");

            }
        }

        private List<List<object>> VehicleNumberData = new List<List<object>>
        {
            new List<object>{500000, "$", "Обычный"},//0
            new List<object>{5000, "RB", "Редкий"},//1
            new List<object>{7000, "RB", "Уникальный"},//2
            new List<object>{10000, "RB", "Уникальный"},//3
            new List<object>{15000, "RB", "Люкс"},//4
            new List<object>{35000, "RB", "Люкс"}//5
            
        };
        public static int GetVehicleNumberPrice(string number)=>NeptuneEvo.Database.PurchaseStore.PlateTier(number);

        [RemoteEvent("server.donate.buyVehNumber")]
        public void BuyVehNumber(ExtPlayer player, string number)
        {
            var accountData = player.GetAccountData();
            if (accountData == null) return;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) return;
            
            if (!FunctionsAccess.IsWorking("donatebuyVehNumber"))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FunctionOffByAdmins), 3000);
                return;
            }
            number=number?.ToUpperInvariant();
            if(!NeptuneEvo.Database.PurchaseStore.ValidPlate(number))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.IncorrectInputNewNumber), 3000);
                return;
            }
            
            var numberData = VehicleNumberData[GetVehicleNumberPrice(number)];

            var money = Convert.ToInt32(numberData[0]);
            
            if (numberData[1].ToString() == "$" && UpdateData.CanIChange(player, money, true) != 255) return;
            if (numberData[1].ToString() == "RB" && accountData.RedBucks < money)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }
            bool cashPayment=numberData[1].ToString()=="$";
            var result=NeptuneEvo.Database.Models.Money.BuyInventoryItem(player,money,cashPayment,ItemId.VehicleNumber,1,number);
            if(result?.Applied!=true)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка номера не выполнена. Проверьте баланс и наличие.",3000);return;
            }
            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"Номер приобретён и доставлен на склад посылок.",3000);
            //client.donate.close
            Trigger.ClientEvent(player, "client.donate.close");
        }
        
        private List<List<object>> SimData = new List<List<object>>
        {
            new List<object>{55000, "RB", "Люкс"},//0
            new List<object>{45000, "RB", "Люкс"},//1
            new List<object>{35000, "RB", "Люкс"},//2
            new List<object>{25000, "RB", "Редкий"},//3
            new List<object>{20000, "RB", "Редкий"},//4
            new List<object>{15000, "RB", "Уникальный"},//5
            new List<object>{10000, "RB", "Уникальный"},//6
            new List<object>{7500, "RB", "Уникальный"},//7
            new List<object>{5000, "RB", "Обычный"},//8
            
        };
        
        [RemoteEvent("server.donate.simChange.quote")]
        public void QuoteSimChange(ExtPlayer player,int number,int request,int actor)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
            if(session==null||character==null||actor!=character.UUID||request<=0)return;
            int price=0,oldNumber=character.Sim;
            bool Current()=>Chars.Repository.NumberChangeActor(player,account,character,session,oldNumber);
            void Reply(string status,string token="")
            {
                if(ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetCharacterData(),character)&&session.IsConnect)
                    Trigger.ClientEvent(player,"client.donate.simChange.quote",request,actor,number,price,token,status);
            }
            lock(session.SimNumberChangeGate)
            {
                if(request<=session.SimNumberChangeLastRequest)return;
                session.SimNumberChangeLastRequest=request;
                session.SimNumberChangeQuote=null;
                long now=Environment.TickCount64;
                if(now<session.SimNumberChangeNextQuote){Reply("error");return;}
                session.SimNumberChangeNextQuote=now+500;
            }
            if(!FunctionsAccess.IsWorking("donatebuySim")||!Database.SimNumberChangeStore.TryPrice(number,out price)){Reply("error");return;}
            if(!Current()){Reply("unavailable");return;}
            try
            {
                using var db=new global::Database.ServerBD("MainDB");
                bool available=Database.SimNumberChangeStore.Available(db,actor,oldNumber,number);
                lock(session.SimNumberChangeGate)
                {
                    if(session.SimNumberChangeLastRequest!=request||!Current())return;
                    if(!available){Reply("unavailable");return;}
                    var quote=new SimNumberChangeQuote(actor,oldNumber,number,price,request,account,character,session);
                    session.SimNumberChangeQuote=quote;
                    Reply("available",quote.Token);
                }
            }
            catch(Exception e){Log.Write($"SIM change quote failed: {e.GetType().Name}",nLog.Type.Error);Reply("error");}
        }

        [RemoteEvent("server.donate.simChange.cancel")]
        public void CancelSimChange(ExtPlayer player,string token,int actor)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();
            if(session==null||character==null||actor!=character.UUID)return;
            lock(session.SimNumberChangeGate)
                if(session.SimNumberChangeQuote?.Actor==actor&&session.SimNumberChangeQuote.Token==token)
                    session.SimNumberChangeQuote=null;
        }

        [RemoteEvent("server.donate.simChange.confirm")]
        public void ConfirmSimChange(ExtPlayer player,string token,int request,int actor)
        {
            var session=player.GetSessionData();var character=player.GetCharacterData();var account=player.GetAccountData();
            if(session==null||character==null||actor!=character.UUID||request<=0)return;
            SimNumberChangeQuote quote;
            lock(session.SimNumberChangeGate)
            {
                quote=session.SimNumberChangeQuote;
                if(quote==null||quote.Actor!=actor||quote.Request!=request||quote.Token!=token)return;
                session.SimNumberChangeQuote=null;
            }
            bool? applied=false;
            if(quote.Expires>=DateTime.UtcNow&&ReferenceEquals(quote.Account,account)&&ReferenceEquals(quote.Character,character)&&
                ReferenceEquals(quote.Session,session)&&FunctionsAccess.IsWorking("donatebuySim"))
                applied=Database.Models.Money.CommitSimNumberChange(player,actor,quote.OldNumber,quote.Number,quote.Price);
            if(ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetCharacterData(),character)&&session.IsConnect)
                Trigger.ClientEvent(player,"client.donate.simChange.result",request,actor,quote.Number,
                    applied==true?"applied":applied==false?"rejected":"uncertain");
        }

        [RemoteEvent("server.donate.buySim")]
        public void BuyVehNumber(ExtPlayer player, int sim)
        {
            var accountData = player.GetAccountData();
            if (accountData == null) return;
            
            var characterData = player.GetCharacterData();
            if (characterData == null) return;
            
            if (!FunctionsAccess.IsWorking("donatebuySim"))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.FunctionOffByAdmins), 3000);
                return;
            }

            if (sim < 1 || sim > 999_999_999)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Неверный формат номера", 3000);
                return;
            }
            
            if (Players.Phone.Sim.Repository.Contains(sim))
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Номер уже существует", 3000);
                return;
            }

            var numberData = SimData[sim.ToString().Length - 1];

            var money = Convert.ToInt32(numberData[0]);
            
            if (accountData.RedBucks < money)
            {
                Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, LangFunc.GetText(LangType.Ru, DataName.NetRB), 3000);
                return;
            }
            if(characterData.Sim!=-1)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"У вас уже есть SIM-карта. Вторую купить нельзя.",3000);return;
            }
            var result=NeptuneEvo.Database.Models.Money.BuyFirstSim(player,money,sim);
            if(result?.Applied!=true)
            {
                Notify.Send(player,NotifyType.Error,NotifyPosition.BottomCenter,"Покупка SIM не выполнена. Проверьте баланс, наличие номера и имеющиеся SIM-карты.",3000);return;
            }
            Notify.Send(player,NotifyType.Success,NotifyPosition.BottomCenter,"SIM-карта активирована в телефоне.",3000);
            //client.donate.close
            Trigger.ClientEvent(player, "client.donate.close");
        }

    }
}
