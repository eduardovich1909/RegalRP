using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Core;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using Localization;
using NeptuneEvo.BattlePass.Models;
using NeptuneEvo.Quests;

namespace NeptuneEvo.Character.Create
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Core.Character.Create");
        public static async Task<int> Create(ExtPlayer player,int slot,string firstName,string lastName,PlayerCustomization custom,IReadOnlyList<(int slot,int id,string data)> starter)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) return -1;
                var accountData = player.GetAccountData();
                if (accountData == null) return -1;
                if(!sessionData.IsConnect||!sessionData.BalanceWritesOpen||player.IsCharacterData()||custom==null||
                    !NeptuneEvo.Database.CreatorStore.ValidName(firstName,lastName)||slot<0||slot>=accountData.Chars.Count||slot>=9||
                    (!Main.ServerSettings.IsMerger&&slot>=3)||accountData.Chars[slot]!=-1)
                {Trigger.ClientEvent(player,"client.characters.create.error","Некорректное имя или недоступный слот");return -1;}

                string fullname = $"{firstName}_{lastName}";
                var characterData = new CharacterData
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Gender = custom.Gender==1,
                    Licenses = new List<bool>() { false, false, false, false, false, false, false, false, false },
                    Achievements = new List<bool>(),
                    SpawnPos = Customization.GetSpawnPos(),
                };


                for (uint i = 0; i != 401; i++) characterData.Achievements.Add(false);

                characterData.Money = Main.MoneySettings.CreateCharMoney;

                await using var db = new ServerBD("MainDB");//В отдельном потоке

                var record=new Characters
                {
                    Firstname = characterData.FirstName,
                    Lastname = characterData.LastName,
                    Gender = (sbyte)Convert.ToInt32(characterData.Gender),
                    Health = characterData.Health,
                    Armor = characterData.Armor,
                    Lvl = characterData.LVL,
                    Exp = characterData.EXP,
                    SurvivalHunger = characterData.Survival.Hunger,
                    SurvivalThirst = characterData.Survival.Thirst,
                    SurvivalMs = characterData.Survival.Milliseconds,
                    SurvivalRevision = characterData.Survival.Revision,
                    Money = (int)characterData.Money,
                    Bank = 0,
                    Work = characterData.WorkID,
                    Drugaddi = characterData.DrugsAddiction,
                    Arrest = characterData.ArrestTime,
                    Demorgan = characterData.DemorganTime,
                    Wanted = JsonConvert.SerializeObject(characterData.WantedLVL),
                    Biz = JsonConvert.SerializeObject(characterData.BizIDs),
                    Adminlvl = characterData.AdminLVL,
                    Licenses = JsonConvert.SerializeObject(characterData.Licenses),
                    Unwarn = characterData.Unwarn,
                    Unmute = characterData.Unmute,
                    Warns = characterData.Warns,
                    Onduty = characterData.OnDutyName,
                    Lasthour = characterData.LastHourMin,
                    Hotel = characterData.HotelID,
                    Hotelleft = characterData.HotelLeft,
                    Contacts = JsonConvert.SerializeObject(characterData.Contacts),
                    Achiev = JsonConvert.SerializeObject(characterData.Achievements),
                    Sim = characterData.Sim,
                    PetName = "null",
                    Pos = JsonConvert.SerializeObject(characterData.SpawnPos),
                    Createdate = characterData.CreateDate,
                    Demorganinfo = JsonConvert.SerializeObject(new DemorganInfo()),
                    Warninfo = JsonConvert.SerializeObject(new WarnInfo()),
                    Time = JsonConvert.SerializeObject(new TimeInfo()),
                    Deaths = 0,
                    Kills = 0,
                    Earnedmoney = 0,
                    Eattimes = 0,
                    Revived = 0,
                    Handshaked = 0,
                    Jobskills = JsonConvert.SerializeObject(characterData.JobSkills),
                    Refcode = characterData.RefCode,
                    WeddingName = "",
                    IsBannedMP = false,
                    BanMPReason = "",
                    IsBannedCrime = false,
                    BanCrimeReason = "",
                    MissionTask = "{}", 
                    SelectedQuest = Zdobich.QuestName,
                    FractionTasksData = "[]"
                };

                NeptuneEvo.Database.CreatorCreation created;
                lock(accountData)
                {
                    if(!sessionData.IsConnect||!sessionData.BalanceWritesOpen||player.IsCharacterData()||accountData.Chars[slot]!=-1)return -1;
                    try
                    {
                        created=NeptuneEvo.Database.CreatorStore.Create(db,accountData.Login,slot,Main.ServerSettings.IsMerger,record,Customization.CreatorAppearanceRow(0,custom),starter);
                    }
                    catch(Exception e)
                    {
                        accountData.PurchaseStateUncertain=true;sessionData.BalanceWritesOpen=false;
                        Log.Write($"Character creation persistence uncertain: {e.GetType().Name}",nLog.Type.Error);
                        Trigger.ClientEvent(player,"client.characters.create.error","Результат создания неизвестен. Перезайдите для проверки слота.");return -1;
                    }
                    if(created==null){Trigger.ClientEvent(player,"client.characters.create.error","Имя занято или слот недоступен");return -1;}
                    characterData.UUID=created.Uuid;characterData.Bank=created.Bank;
                    characterData.PersistedProgressLevel=characterData.LVL;
                    characterData.PersistedProgressExp=characterData.EXP;
                    characterData.LicensePersistenceBaseline = NeptuneEvo.Database.LicenseSnapshotRules.Normalize(characterData.Licenses);
                    accountData.Chars[slot]=created.Uuid;Main.Usernames[accountData.Login]=accountData.Chars;
                    Bank.Accounts.TryAdd(created.Bank,new Bank.Data{ID=created.Bank,Type=1,Holder=fullname,Balance=0});
                    Main.PlayerBankAccs.TryAdd(fullname,created.Bank);
                    foreach(var item in created.Clothes)
                    {
                        Chars.Repository.AddInventoryArray(item.DataId,item.Location);
                        if(!Chars.Repository.ItemsData[item.DataId][item.Location].TryAdd(item.SlotId.Value,
                            new Chars.Models.InventoryItemData(item.AutoId,(Chars.Models.ItemId)item.ItemId.Value,item.ItemCount.Value,item.ItemData,item.SlotId.Value)))
                            sessionData.BalanceWritesOpen=false;
                    }
                }

                Main.PlayerUUIDs.TryAdd(fullname, characterData.UUID);
                Main.PlayerNames.TryAdd(characterData.UUID, fullname);
                // The committed character remains selectable if the player disconnected during creation.
                if(!sessionData.IsConnect||player.GetSessionData()!=sessionData)return characterData.UUID;
                player.SetCharacterData(characterData);
                player.SetCustomization(custom);
                Main.PlayerUUIDToPlayerId[characterData.UUID] = player.Value;
                player.SetUUID(characterData.UUID);
                
                var battlePassData = await BattlePass.Repository.Load(db, characterData.UUID);
                player.SetBattlePassData(battlePassData);
                player.SetMissionTask(new MissionData());
                
                if (Character.Repository.LoginsBlck.Contains(accountData.Login)) 
                    GameLog.Connected(fullname, characterData.UUID, sessionData.RealSocialClub, sessionData.RealHWID, sessionData.Value, "-", accountData.Login); // Пошли нахуй дети шлюх, которые сливают IP
                else 
                    GameLog.Connected(fullname, characterData.UUID, sessionData.RealSocialClub, sessionData.RealHWID, sessionData.Value, sessionData.Address, accountData.Login);
                
                if (!Main.Characters.Contains(player))
                    Main.Characters.Add(player);

                //

                var questsData = await Quests.qMain.Load(db, characterData.UUID);

                //
                
                var phoneData = await Players.Phone.Repository.Load(db, characterData.UUID, characterData.Sim, characterData.Contacts);

                NAPI.Task.Run(() =>
                {
                    try
                    {
                        sessionData = player.GetSessionData();
                        if (sessionData == null) 
                            return;
                        if (!sessionData.IsConnect) 
                            return;
                        //
                                                
                        player.Name = fullname;
                        player.SetName(fullname);
                        GameLog.AccountLog(accountData.Login, accountData.HWID, accountData.IP, accountData.SocialClub, $"Создан персонаж {characterData.FirstName} {characterData.LastName}");
                        
                        player.SetSharedData("NewUser", true);
                        
                        //

                        Quests.qMain.InitQuests(player, questsData, isSpawn: true);
                            
                        //
                            
                        Players.Phone.Repository.Init(player, phoneData);

                        //
                        
                        Chars.Repository.LoadCharItemsData(player);
                        
                        //
                    }
                    catch (Exception e)
                    {
                        Log.Write($"Create Task Exception: {e.ToString()}");
                    }
                });
                return characterData.UUID;
            }
            catch (Exception e)
            {
                Log.Write($"Create Exception: {e.GetType().Name}");
                if(player.GetSessionData()?.IsConnect==true)Trigger.ClientEvent(player,"client.characters.create.error","Не удалось завершить вход. Если персонаж сохранён, перезайдите и выберите его.");
                return -1;
            }
        }

    }
}
