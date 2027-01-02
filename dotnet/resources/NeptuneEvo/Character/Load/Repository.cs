using Database;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using LinqToDB;
using NeptuneEvo.Accounts;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Chars.Models;
using NeptuneEvo.Core;
using NeptuneEvo.MoneySystem;
using NeptuneEvo.Players;
using NeptuneEvo.Players.Models;
using Newtonsoft.Json;
using Redage.SDK;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NeptuneEvo.BattlePass.Models;
using NeptuneEvo.Table.Tasks.Models;

namespace NeptuneEvo.Character.Load
{
    public class Repository
    {
        private static readonly nLog Log = new nLog("Core.Character.Load");

        public static async Task Load(ExtPlayer player, int uuid, int spawnid)
        {
            try
            {
                var sessionData = player.GetSessionData();
                if (sessionData == null) 
                    return;
                
                var accountData = player.GetAccountData();
                if (accountData == null) 
                    return;

                if (player.IsCharacterData()) 
                    return;

                if (!sessionData.IsConnect || !Functions.SecurityRules.ValidCharacterSelection(uuid, spawnid) ||
                    !accountData.Chars.Contains(uuid) || Main.GetPlayerByUUID(uuid) != null ||
                    Players.Disconnect.Repository.SavingAccounts.IsActive(accountData.Login.ToLowerInvariant()))
                {
                    Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, "Персонаж ещё занят или сохраняется. Повторите позже.", 3000);
                    return;
                }

                await using var db = new ServerBD("MainDB");//В отдельном потоке

                var ban = await db.Banned
                    .AnyAsync(v => v.Uuid == uuid && v.Until > DateTime.Now);

                if (ban)
                {
                    Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, "Ты не пройдёшь!", 4000);
                    return;
                }
                
                if (!await NeptuneEvo.Database.Models.Money.FlushWallet(db, uuid))
                {
                    Notify.Send(player, NotifyType.Error, NotifyPosition.BottomCenter, "Сохранение баланса ещё не завершено. Попробуйте позже.", 4000);
                    return;
                }
                var character = await db.Characters
                    .Where(v => v.Uuid == uuid)
                    .FirstOrDefaultAsync();
                
                if (character != null)
                {
                    if (character.IsDelete)
                    {
                        Notify.Send(player, NotifyType.Warning, NotifyPosition.BottomCenter, "Ты не пройдёшь!", 4000);
                        return;
                    }
                    string fullname = $"{character.Firstname}_{character.Lastname}";

                    var characterData = new CharacterData
                    {
                        UUID = character.Uuid,
                        FirstName = character.Firstname,
                        LastName = character.Lastname,
                        Gender = Convert.ToBoolean(character.Gender),
                        Health = (int)character.Health,
                        Armor = (int)character.Armor,
                        LVL = (int)character.Lvl,
                        EXP = (int)character.Exp,
                        PassiveXpMilliseconds = character.PassiveXpMs,
                        PassiveXpRevision = character.PassiveXpRevision,
                        Survival = new NeptuneEvo.Character.SurvivalSnapshot(character.SurvivalHunger,character.SurvivalThirst,character.SurvivalMs,character.SurvivalRevision),
                        PersistedProgressLevel = character.Lvl,
                        PersistedProgressExp = character.Exp,
                        Money = (int)character.Money,
                        Bank = (int)character.Bank,
                        WorkID = (int)character.Work,
                        DrugsAddiction = Convert.ToUInt16(character.Drugaddi),
                        ArrestTime = (int)character.Arrest,
                        DemorganTime = (int)character.Demorgan,
                        AdminLVL = (int)character.Adminlvl,
                        Unwarn = (DateTime)character.Unwarn,
                        Unmute = (int)character.Unmute,
                        Warns = (int)character.Warns,
                        OnDutyName = character.Onduty,
                        LastHourMin = (int)character.Lasthour,
                        HotelID = (int)character.Hotel,
                        HotelLeft = (int)character.Hotelleft,
                        Sim = (int)character.Sim,
                        PetName = character.PetName,
                        CreateDate = (DateTime)character.Createdate,
                        Deaths = Convert.ToUInt64(character.Deaths),
                        Kills = Convert.ToUInt64(character.Kills),
                        EarnedMoney = Convert.ToUInt64(character.Earnedmoney),
                        EatTimes = Convert.ToUInt64(character.Eattimes),
                        Revived = Convert.ToUInt64(character.Revived),
                        Handshaked = Convert.ToUInt64(character.Handshaked),
                        RefCode = Convert.ToString(character.Refcode),
                        WeddingUUID = Convert.ToInt32(character.WeddingUUID),
                        WeddingName = Convert.ToString(character.WeddingName),
                        IsBannedMP = Convert.ToBoolean(character.IsBannedMP),
                        BanMPReason = Convert.ToString(character.BanMPReason),
                        IsBannedCrime = Convert.ToBoolean(character.IsBannedCrime),
                        BanCrimeReason = Convert.ToString(character.BanCrimeReason),
                        SelectedQuest = character.SelectedQuest,
                        IsForbesShow = character.IsForbesShow,
                        IsLucky = character.IsLucky
                    };
                    try
                    {
                        characterData.DemorganInfo = JsonConvert.DeserializeObject<DemorganInfo>(character.Demorganinfo);
                    }
                    catch
                    {
                        characterData.DemorganInfo = new DemorganInfo();
                    }

                    try
                    {
                        characterData.WarnInfo = JsonConvert.DeserializeObject<WarnInfo>(character.Warninfo);
                    }
                    catch
                    {
                        characterData.WarnInfo = new WarnInfo();
                    }
                    try
                    {
                        characterData.Time = JsonConvert.DeserializeObject<TimeInfo>(character.Time);
                    }
                    catch
                    {
                        characterData.Time = new TimeInfo();
                    }
                    try
                    {
                        characterData.WantedLVL = JsonConvert.DeserializeObject<WantedLevel>(character.Wanted);
                    }
                    catch
                    {
                        characterData.WantedLVL = null;
                    }
                    try
                    {
                        characterData.BizIDs = NeptuneEvo.Core.BusinessManager.BizList.Values.Where(b=>b.Owner==fullname).Select(b=>b.ID).ToList();
                    }
                    catch
                    {
                        characterData.BizIDs = new List<int>();
                    }

                    if (NeptuneEvo.Core.OrganizationOptions.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationLeader.IsActorPending(uuid)||NeptuneEvo.Core.VehicleTuning.IsActorPending(uuid)||NeptuneEvo.Core.HouseUpgrade.IsActorPending(uuid)||NeptuneEvo.Core.GarageUpgrade.IsActorPending(uuid)||NeptuneEvo.Core.FurnitureTrade.IsActorPending(uuid)||NeptuneEvo.Core.OrgEvacuation.IsActorPending(uuid)||NeptuneEvo.Core.Impound.IsActorPending(uuid)||NeptuneEvo.Core.Carwash.IsActorPending(uuid)||NeptuneEvo.Core.ClothesPurchase.IsActorPending(uuid)||NeptuneEvo.Core.AppearancePurchase.IsActorPending(uuid)||NeptuneEvo.Core.PetPurchase.IsActorPending(uuid)||NeptuneEvo.Core.VirtualCatalogPurchase.IsActorPending(uuid)||NeptuneEvo.Core.ClothesPurchase.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.GarageUpgrade.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.OrganizationOptions.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.OrganizationLeader.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.OrganizationUpgrade.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationUpgrade.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.StateBusinessPurchase.IsActorPending(uuid)||NeptuneEvo.Core.PersonalShowroom.IsActorPending(uuid)||NeptuneEvo.Core.PersonalShowroom.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.OrganizationFleetPurchase.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationFleetPurchase.IsLoginPending(player.GetAccountData()?.Login)||NeptuneEvo.Core.OrganizationDissolution.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationCreation.IsActorPending(uuid)||NeptuneEvo.Core.StateHousePurchase.IsActorPending(uuid)||NeptuneEvo.Core.OrganizationCash.IsActorPending(uuid)||NeptuneEvo.Core.FactionStockMoney.IsActorPending(uuid)||NeptuneEvo.Core.VirtualBagRedemption.IsActorPending(uuid)||NeptuneEvo.Core.PublicSafeCycle.IsActorPending(uuid))
                    {
                        characterData.PurchaseProgressUncertain=true;
                        sessionData.BalanceWritesOpen=false;
                    }
                    if (!NeptuneEvo.Character.PassiveProgressRules.ValidRemainder(characterData.PassiveXpMilliseconds))
                    {
                        characterData.PurchaseProgressUncertain = true;
                        sessionData.BalanceWritesOpen = false;
                        Log.Write($"Invalid stored passive XP remainder for character {uuid}.", nLog.Type.Error);
                    }
                    if (!characterData.Survival.Valid)
                    {
                        characterData.SurvivalStateUncertain = true;
                        Log.Write($"Invalid stored survival snapshot for character {uuid}.", nLog.Type.Error);
                    }
                    var loadedLicenses = NeptuneEvo.Database.LicenseSnapshotRules.Decode(character.Licenses);
                    characterData.Licenses = loadedLicenses ?? Enumerable.Repeat(false, 9).ToList();
                    characterData.LicensePersistenceBaseline = NeptuneEvo.Database.LicenseSnapshotRules.Normalize(loadedLicenses);
                    if (loadedLicenses == null)
                    {
                        characterData.LicenseStateUncertain = true;
                        sessionData.BalanceWritesOpen = false;
                        Log.Write($"Invalid stored license snapshot for character {uuid}; recheck persistence.", nLog.Type.Error);
                    }
                    try
                    {
                        characterData.Achievements = JsonConvert.DeserializeObject<List<bool>>(character.Achiev);
                        if (characterData.Achievements == null)
                        {
                            characterData.Achievements = new List<bool>();
                            for (uint i = 0; i != 401; i++) 
                                characterData.Achievements.Add(false);
                        }
                    }
                    catch
                    {
                        characterData.Achievements = new List<bool>();
                        for (uint i = 0; i != 401; i++) 
                            characterData.Achievements.Add(false);
                    }

                    try
                    {
                        characterData.Contacts = JsonConvert.DeserializeObject<Dictionary<int, string>>(character.Contacts);
                    }
                    catch
                    {
                        characterData.Contacts = new Dictionary<int, string>();
                    }

                    try
                    {
                        characterData.JobSkills = JsonConvert.DeserializeObject<Dictionary<int, int>>(character.Jobskills);
                    }
                    catch
                    {
                        characterData.JobSkills = new Dictionary<int, int>();
                    }

                    var memberOrganizationData = Organizations.Manager.GetOrganizationMemberData(characterData.UUID);
                    if (memberOrganizationData != null)
                    {
                        var organizationData = Organizations.Manager.GetOrganizationData(memberOrganizationData.Id);
                        if (memberOrganizationData.Rank == 2 && organizationData != null && organizationData.OwnerUUID == -1)
                        {
                            organizationData.OwnerUUID = character.Uuid;
                            await db.Organizations
                                .Where(v => v.Organization == organizationData.Id)
                                .Set(v => v.OwnerUUID, character.Uuid)
                                .UpdateAsync();
                        }
                        if (memberOrganizationData.UUID == -1)
                        {
                            await db.Orgranks
                                .Where(v => v.Name == $"{characterData.FirstName}_{characterData.LastName}")
                                .Set(v => v.Uuid, character.Uuid)
                                .UpdateAsync();
                        }
                    }
                    characterData.BankMoney = (int)Bank.GetBalance(characterData.Bank);

                    //charData.Time = Main.GetCurrencyTime(player, charData.Time);
                    if (character.Pos == null || character.Pos.Contains("NaN") || character.Pos.Contains("null"))
                    {
                        if (characterData.LVL <= 0) 
                            characterData.SpawnPos = Customization.GetSpawnPos(); // На спавне новичков
                        else 
                            characterData.SpawnPos = new Vector3(-388.5015, -190.0172, 36.19771); // У мэрии
                    }
                    else characterData.SpawnPos = JsonConvert.DeserializeObject<Vector3>(character.Pos);

                    characterData.Friends = await Friend.Repository.Load(db, fullname);

                    //

                    characterData.QuestsData = await Quests.qMain.Load(db, characterData.UUID);

                    //

                    characterData.ConfigData = await BindConfig.Repository.Load(db, characterData.UUID);

                    //

                    characterData.ChatData = await Config.Repository.Load(db, characterData.UUID);

                    //

                    var pets = await PedSystem.Pet.Repository.LoadPlayerPet(db, characterData.UUID);

                    //
                    
                    var customPlayerData = await LoadCustomization(db, character.Uuid);

                    //
                    
                    var battlePassData = await BattlePass.Repository.Load(db, character.Uuid);

                    //
                    
                    var phoneData = await Players.Phone.Repository.Load(db, character.Uuid, characterData.Sim, characterData.Contacts);

                    //

                    var fractionTasksData = JsonConvert.DeserializeObject<TableTaskPlayerData[]>(character.FractionTasksData);
                    

                    lock(NeptuneEvo.Character.Change.Repository.Gate)
                    {
                        if(!sessionData.IsConnect||player.GetSessionData()!=sessionData||player.IsCharacterData()||Main.GetPlayerByUUID(uuid)!=null)return;
                        var identity=db.Characters.Where(c=>c.Uuid==uuid&&!c.IsDelete).Select(c=>new{c.Firstname,c.Lastname}).SingleOrDefault();
                        if(NeptuneEvo.Character.Change.Repository.IsBlocked(uuid)||identity==null||identity.Firstname!=characterData.FirstName||identity.Lastname!=characterData.LastName)
                        {Notify.Send(player,NotifyType.Warning,NotifyPosition.BottomCenter,"Имя персонажа изменилось. Повторите выбор после обновления.",3000);return;}
                        player.SetCharacterData(characterData);
                        Main.PlayerUUIDToPlayerId[characterData.UUID]=player.Value;
                        accountData.LastSelectCharUUID=uuid;player.SetUUID(characterData.UUID);
                    }

                    if (NeptuneEvo.Character.Repository.LoginsBlck.Contains(accountData.Login))
                        GameLog.Connected(fullname, characterData.UUID, sessionData.RealSocialClub,
                            sessionData.RealHWID, sessionData.Value, "-", accountData.Login);
                    else 
                        GameLog.Connected(fullname, characterData.UUID, sessionData.RealSocialClub, sessionData.RealHWID, sessionData.Value, sessionData.Address, accountData.Login);
                    
                    if (!Main.Characters.Contains(player))
                        Main.Characters.Add(player);

                    player.SetCustomization(customPlayerData);
                    
                    //
                    int indexCase = 0;
                    foreach(var caseCount in accountData.FreeCase)
                    {
                        if (caseCount > 0)
                        {
                            Chars.Repository.AddNewItemWarehouse(player, ItemId.Case0 + indexCase, caseCount);
                        }
                        indexCase++;
                    }
                    accountData.FreeCase = new int[3] { 0, 0, 0 };
                    
                    //

                    if (characterData.AdminLVL >= 1 && characterData.AdminLVL <= 5)
                        Trigger.SendToAdmins(1, $"!{{#FFB833}}[A] {fullname} авторизовался ({characterData.AdminLVL} lvl)");

                    //

                    var missionTask = JsonConvert.DeserializeObject<MissionData>(character.MissionTask) ?? new MissionData();
                    if (!BattlePass.Repository.ReconcileRetiredBlackMarketMission(battlePassData, missionTask))
                        Log.Write("Retired battle pass task replacement could not be prepared; original progress preserved.", nLog.Type.Warn);
                    
                    //
                    
                    NAPI.Task.Run(() =>
                    {
                        try
                        {
                            sessionData = player.GetSessionData();
                            if (sessionData == null) 
                                return;
                            
                            if (!sessionData.IsConnect)
                                return;

                            Main.HelloText(player);

                            // Ну а ты как хотел? :j3r:
                            string a = "4q2QINCl0L7Rh9C10YjRjCDRgdC00LXQu9Cw0YLRjCDRgdCy0L7QuSDRgdC10YDQstC10YAg0LXRidC1INC70YPRh9GI0LU/INCf0L7Qu9GD0YfQsNC5INCx0LXRgdC/0LvQsNGC0L3Ri9C1INC+0LHQvdC+0LLQu9C10L3QuNGPINC00LvRjyDRjdGC0L7Qs9C+INC80L7QtNCwINC4INC90LUg0YLQvtC70YzQutC+LCDQt9Cw0YXQvtC00Lgg0L3QsCDRgdCw0LnRgiAtIH5ofn55flJBR0VNUC5QUk9+c34u";
                            Trigger.SendChatMessage(player, Encoding.UTF8.GetString(Convert.FromBase64String(a)));

                            //

                            player.FractionTasksData = fractionTasksData;
                            
                            //

                            player.Name = fullname;
                            player.SetName(fullname);

                            //



                            //

                            Friend.Repository.Init(player, characterData.Friends);

                            //

                            Config.Repository.Init(player, characterData.ChatData);

                            //
                            
                            if (characterData.ConfigData.AnimBind.Length == 0)
                                characterData.ConfigData.AnimBind = "[0,0,0,0,0,0,0,0,0,0]";
                            
                            if (characterData.ConfigData.AnimFavorites.Length == 0)
                                characterData.ConfigData.AnimFavorites = "[]";
                            
                            BindConfig.Repository.Init(player, characterData.ConfigData);

                            //

                            Quests.qMain.InitQuests(player, characterData.QuestsData, isSpawn: true);

                            //

                            PedSystem.Pet.Repository.InitPlayerPet(player, pets);
                            
                            //
                            
                            player.SetBattlePassData(battlePassData);
                            
                            //
                            
                            if (missionTask == null)
                                player.SetMissionTask(new MissionData());
                            else 
                                player.SetMissionTask(missionTask);
                            
                            //
                            
                            Players.Phone.Repository.Init(player, phoneData);

                            //

                            if (!sessionData.IsConnect || player.GetSessionData() != sessionData) return;
                            sessionData.oldPlayerStats = null;
                            sessionData.LastProfileStatsRequestUtc = DateTime.MinValue;
                            Trigger.ClientEvent(player, "client.character.selection.accepted", characterData.UUID);
                            Spawn.Repository.Spawn(player);
                            Chars.Repository.RouletteRecover(player);

                            //
                            bool pendingEdit;
                            using(var creatorDb=new ServerBD("MainDB"))pendingEdit=NeptuneEvo.Database.CreatorStore.HasPending(creatorDb,accountData.Login,characterData.UUID);
                            if(pendingEdit)Customization.SendToCreator(player,1);
                            else if(customPlayerData!=null)Main.ClientEvent_Spawn(player,spawnid);
                            else Customization.SendToCreator(player,0);
                        }
                        catch (Exception e)
                        {
                            Log.Write($"Load({uuid}) Task Exception: {e.ToString()}");
                        }
                    });
                }
            }
            catch (Exception e)
            {
                Log.Write($"Load({uuid}) Exception: {e.ToString()}");
            }
        }
        private static async Task<PlayerCustomization> LoadCustomization(ServerBD db, int uuid)
        {
            try
            {
                var customizationPlayer = await db.Customization
                                        .Where(c => c.Uuid == uuid)
                                        .FirstOrDefaultAsync();
                
                if (customizationPlayer == null)
                    return null;
                
                if(customizationPlayer.Iscreated==0)return null;
                else
                {
                    return new PlayerCustomization
                    {
                        Gender = Convert.ToInt32(customizationPlayer.Gender),
                        Parents = JsonConvert.DeserializeObject<ParentData>(customizationPlayer.Parents),
                        Features = JsonConvert.DeserializeObject<float[]>(customizationPlayer.Features),
                        Appearance = JsonConvert.DeserializeObject<AppearanceItem[]>(customizationPlayer.Appearance),
                        Hair = JsonConvert.DeserializeObject<HairData>(customizationPlayer.Hair),
                        EyeColor = Convert.ToInt32(customizationPlayer.Eyec),
                        Tattoos = JsonConvert.DeserializeObject<Dictionary<int, List<Tattoo>>>(customizationPlayer.Tattoos)
                    };
                }
            }
            catch (Exception e)
            {
                // Keep the original row for recovery; do not erase it on parse failure.
                Log.Write($"Load({uuid}) Custom Exception: {e.ToString()}");
            }
            return null;
        }
    }
}
