using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using GTANetworkAPI;
using NeptuneEvo.Accounts;
using NeptuneEvo.Accounts.Models;
using NeptuneEvo.Character;
using NeptuneEvo.Character.Models;
using NeptuneEvo.Chars;
using NeptuneEvo.Core;
using NeptuneEvo.Fractions;
using NeptuneEvo.Fractions.Player;
using NeptuneEvo.Functions;
using NeptuneEvo.Handles;
using NeptuneEvo.Players.Models;
using NeptuneEvo.VehicleData.LocalData;
using NeptuneEvo.VehicleData.LocalData.Models;
using Newtonsoft.Json;
using Redage.SDK;
using AssetData=NeptuneEvo.VehicleData.Models.VehicleData;

namespace NeptuneEvo.Players.AdminPanel
{
    /// <summary>Server-only, permission-filtered administration UI. No command evaluation.</summary>
    public sealed class Repository : Script
    {
        private const int MaxPlayers=128,MaxVehicles=128;
        private static readonly nLog Log=new nLog("Regal.AdminPanel");
        private static readonly ConditionalWeakTable<SessionData,PanelState> States=new ConditionalWeakTable<SessionData,PanelState>();
        private static long Now()=> (long)(Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency);

        private sealed class PlayerBinding
        {
            internal readonly ExtPlayer Player;
            internal readonly AccountData Account;
            internal readonly CharacterData Character;
            internal readonly SessionData Session;
            internal readonly int Id,Uuid,Rank;
            internal readonly AdminPanelIdentity Proof;
            internal PlayerBinding(ExtPlayer player,AccountData account,CharacterData character,SessionData session)
            {
                Player=player;Account=account;Character=character;Session=session;Id=player.Value;Uuid=character.UUID;Rank=character.AdminLVL;
                Proof=new AdminPanelIdentity(player,account,character,session,Id,Uuid);
            }
        }
        private sealed class VehicleBinding
        {
            internal readonly ExtVehicle Vehicle;
            internal readonly VehicleLocalData Local;
            internal readonly int Id,Fraction,Number;
            internal readonly uint Dimension;
            internal readonly string Model,Plate,LocalPlate,By;
            internal readonly VehicleAccess Access;
            internal readonly ExtPlayer Owner;
            internal readonly AssetData Asset;
            internal readonly int SqlId;
            internal readonly long OwnershipEpoch;
            internal VehicleBinding(ExtVehicle vehicle,VehicleLocalData local,AssetData asset)
            {
                Vehicle=vehicle;Local=local;Id=vehicle.Value;Model=vehicle.DisplayName;Plate=vehicle.NumberPlate;
                LocalPlate=local.NumberPlate;Access=local.Access;By=local.By;Owner=local.Owner;
                Fraction=local.Fraction;Number=local.Number;Dimension=vehicle.Dimension;
                Asset=asset;SqlId=asset?.SqlId??0;OwnershipEpoch=asset?.OwnershipEpoch??0;
            }
        }
        private sealed class PanelState
        {
            internal long LastSnapshot=-10000,LastAction=-10000;
            internal PlayerBinding Actor;
            internal AdminPanelScope Scope;
            internal readonly Dictionary<string,PlayerBinding> Players=new Dictionary<string,PlayerBinding>(StringComparer.Ordinal);
            internal readonly Dictionary<string,VehicleBinding> Vehicles=new Dictionary<string,VehicleBinding>(StringComparer.Ordinal);
            internal void Reset(PlayerBinding actor,long now)
            {
                Actor=actor;Scope=new AdminPanelScope(actor.Proof,now);Players.Clear();Vehicles.Clear();
            }
            internal void Invalidate(){Actor=null;Scope=null;Players.Clear();Vehicles.Clear();}
        }

        private static PlayerBinding CurrentPlayer(ExtPlayer player)
        {
            if(player==null||!player.Exists)return null;
            var account=player.GetAccountData();var character=player.GetCharacterData();var session=player.GetSessionData();
            if(account==null||character==null||session==null||!session.IsConnect||!session.LoggedIn||!character.IsSpawned||
                character.UUID<=0||account.Chars==null||!account.Chars.Contains(character.UUID)||
                !ReferenceEquals(Main.GetPlayerByID(player.Value),player)||!ReferenceEquals(Main.GetPlayerByUUID(character.UUID),player))return null;
            return new PlayerBinding(player,account,character,session);
        }
        private static bool CurrentActor(ExtPlayer actor,out PlayerBinding binding)
        {
            binding=CurrentPlayer(actor);
            return binding!=null&&binding.Rank>0&&!Admin.IsServerStoping;
        }
        private static bool Visible(PlayerBinding actor,PlayerBinding target)=>target!=null&&
            AdminPanelPolicy.Visible(actor.Rank,target.Rank,target.Character.ConfigData?.AdminOption?.HideMe==true);
        private static bool PlayerAllowed(PlayerBinding actor,PlayerBinding target)=>Visible(actor,target)&&
            AdminPanelPolicy.CanTarget(actor.Rank,target.Rank,ReferenceEquals(actor.Player,target.Player));

        private static bool Permission(ExtPlayer actor,AdminAction action,int rank)=>
            AdminPanelPolicy.Allowed(action,rank,command=>CommandsAccess.CanUseCmd(actor,command,notify:false));
        private static bool ReadPermission(ExtPlayer actor,string command)=>
            CommandsAccess.CanUseCmd(actor,command,notify:false);

        private static PlayerBinding CurrentTarget(PlayerBinding actor,PlayerBinding old)
        {
            if(old==null)return null;
            var live=CurrentPlayer(old.Player);
            if(live==null||!old.Proof.Matches(live.Proof)||old.Rank!=live.Rank||!PlayerAllowed(actor,live))return null;
            return live;
        }

        private static PlayerBinding FindOwner(string name,IReadOnlyList<PlayerBinding> live)
        {
            if(string.IsNullOrWhiteSpace(name))return null;
            var matches=live.Where(p=>string.Equals(p.Player.Name,name,StringComparison.Ordinal)).Take(2).ToArray();
            return matches.Length==1?matches[0]:null;
        }
        private static bool AllowedOwner(PlayerBinding actor,PlayerBinding holder)
        {
            return holder!=null&&(ReferenceEquals(actor.Player,holder.Player)||PlayerAllowed(actor,holder));
        }
        private static IReadOnlyList<PlayerBinding> LivePlayers()=>NeptuneEvo.Character.Repository.GetPlayers()
            .Select(CurrentPlayer).Where(p=>p!=null).ToList();

        private static VehicleBinding BindVehicle(PlayerBinding actor,ExtVehicle vehicle,IReadOnlyList<PlayerBinding> live)
        {
            if(vehicle==null||!vehicle.Exists)return null;
            var local=vehicle.GetVehicleLocalData();if(local==null)return null;
            // Exclude unknown or superior admin-owned assets and uncontrolled
            // deliveries/rent/events. No arbitrary admin-wide car mutation.
            AssetData asset=null;
            if(local.Owner!=null&&!AllowedOwner(actor,CurrentPlayer(local.Owner)))return null;
            switch(local.Access)
            {
                case VehicleAccess.Admin:
                    if(!AllowedOwner(actor,FindOwner(local.By,live)))return null;
                    break;
                case VehicleAccess.Personal:
                case VehicleAccess.Garage:
                    asset=VehicleManager.GetVehicleToNumber(local.NumberPlate);
                    if(asset==null||asset.SqlId<=0||asset.Number!=local.NumberPlate||
                        !AllowedOwner(actor,FindOwner(asset.Holder,live)))return null;
                    break;
                case VehicleAccess.Fraction:
                    if(local.Fraction<=0||Manager.GetFractionData(local.Fraction)==null)return null;
                    break;
                default:return null;
            }
            // A seated hidden/equal/higher staff member must not be discoverable
            // through transport, even if not the recorded owner.
            if(live.Any(p=>p.Player.IsInVehicle&&ReferenceEquals(p.Player.Vehicle,vehicle)&&
                !ReferenceEquals(actor.Player,p.Player)&&!PlayerAllowed(actor,p)))return null;
            if(local.Occupants!=null&&local.Occupants.Any(p=>p!=null&&!ReferenceEquals(p,actor.Player)&&!AllowedOwner(actor,CurrentPlayer(p))))return null;
            return new VehicleBinding(vehicle,local,asset);
        }
        private static VehicleBinding CurrentVehicle(PlayerBinding actor,VehicleBinding old,IReadOnlyList<PlayerBinding> live)
        {
            if(old==null||old.Vehicle==null||!old.Vehicle.Exists)return null;
            var handles=RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Where(v=>v.Value==old.Id).Take(2).ToArray();
            if(handles.Length!=1||!ReferenceEquals(handles[0],old.Vehicle))return null;
            var fresh=BindVehicle(actor,old.Vehicle,live);
            if(fresh==null||!ReferenceEquals(old.Local,fresh.Local)||old.Id!=fresh.Id||old.Model!=fresh.Model||
                old.Plate!=fresh.Plate||old.LocalPlate!=fresh.LocalPlate||old.Access!=fresh.Access||old.By!=fresh.By||
                old.Fraction!=fresh.Fraction||old.Number!=fresh.Number||old.Dimension!=fresh.Dimension||
                !ReferenceEquals(old.Owner,fresh.Owner)||!ReferenceEquals(old.Asset,fresh.Asset)||old.SqlId!=fresh.SqlId||
                old.OwnershipEpoch!=fresh.OwnershipEpoch)return null;
            return fresh;
        }
        private static bool VehicleAvailable(PlayerBinding actor,VehicleBinding vehicle,AdminAction action,IReadOnlyList<PlayerBinding> live)
        {
            var v=vehicle?.Vehicle;var local=vehicle?.Local;
            if(v==null||local==null||local.IsDeath||local.FuelDepotBlocked||local.MechanicServiceBlocked||
                local.VehLoadedFuel>0||local.BagInUse||local.AttachToPlayer!=null||local.LoaderMats!=null||
                FactionCargo.IsBlocked(vehicle.LocalPlate))return false;
            // Teleporting the admin to the vehicle is non-destructive; still
            // forbids hidden or higher staff through the binding above.
            if(action.Id=="vehicle.teleportTo")return true;
            if(local.Occupants==null||local.Occupants.Count!=0||
                live.Any(p=>p.Player.IsInVehicle&&ReferenceEquals(p.Player.Vehicle,v)))return false;
            if(action.Id=="vehicle.respawn")return vehicle.Access==VehicleAccess.Fraction;
            if(action.Id=="vehicle.deleteAdmin")return vehicle.Access==VehicleAccess.Admin;
            if(action.Id=="vehicle.teleportHere")return v.Dimension==actor.Player.Dimension;
            return true;
        }

        private static bool PlayerCapability(PlayerBinding actor,PlayerBinding target,AdminAction action)
        {
            if(!PlayerAllowed(actor,target))return false;
            var c=target.Character;var s=target.Session;
            switch(action.Id)
            {
                case "player.unmute":return c.Unmute>0;
                case "player.unjail":return c.DemorganTime>1;
                case "player.warn":return c.Warns>=0&&c.Warns<3;
                case "player.unwarn":return c.Warns>0;
                case "player.ban":return c.AdminLVL!=9; // existing method punishes actor if target is Director
                case "player.health":return s.DeathData!=null&&!s.DeathData.IsDying;
                case "player.revive":return s.DeathData?.IsDying==true;
                case "player.spectate":return !s.AdminData.SpMode;
                case "faction.removeLeader":
                    var leader=target.Player.GetFractionMemberData();
                    return leader!=null&&Manager.GetFractionData(leader.Id)?.IsLeader(leader.Rank)==true;
                case "faction.removeMember":
                    return target.Player.GetFractionMemberData()!=null;
                case "faction.removeJob":return c.WorkID>0;
                case "economy.giveCash":case "economy.giveRB":case "economy.giveVIP":
                    return s.BalanceWritesOpen&&!c.PurchaseProgressUncertain&&!target.Account.PurchaseStateUncertain&&!target.Account.ReferralVipUncertain;
                case "admin.grant":return actor.Rank>1&&target.Rank==0;
                case "admin.revoke":case "admin.rank":return target.Rank>=1;
                default:return true;
            }
        }
        private static bool GlobalCapability(PlayerBinding actor,AdminAction action)
        {
            if(action.Id=="admin.stopSpectate")return actor.Session.AdminData.SpMode;
            return true;
        }
        private static bool ExactArguments(PlayerBinding actor,PlayerBinding target,AdminAction action,AdminArguments arguments)
        {
            switch(action.Id)
            {
                case "admin.rank":return target!=null&&AdminPanelPolicy.CanChangeRank(actor.Rank,target.Rank,arguments.Int("rank"));
                case "faction.setLeader":return target!=null&&Manager.GetFractionData(arguments.Int("id"))!=null;
                case "vehicle.createAdmin":
                    return (uint)NAPI.Util.VehicleNameToModel(arguments.Text("model"))!=0&&
                        RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().Count(v=>v.Exists&&v.VehicleLocalData?.Access==VehicleAccess.Admin&&v.VehicleLocalData.By==actor.Player.Name)<10;
                default:return true;
            }
        }

        private static object PlayerRow(PlayerBinding actor,PlayerBinding target,string key,string[] actions)
        {
            long? cash=null,bank=null;uint? dimension=null;
            if(ReadPermission(actor.Player,"checkmoney")&&PlayerAllowed(actor,target))
            {
                cash=target.Character.Money;
                var bankId=target.Character.Bank;
                if(bankId>0&&MoneySystem.Bank.Accounts.TryGetValue(bankId,out var data)&&data.Type==1&&data.Holder==target.Player.Name&&
                    MoneySystem.Bank.RenameBanksAvailable(new[]{bankId}))bank=data.Balance;
            }
            if(ReadPermission(actor.Player,"checkdim")&&PlayerAllowed(actor,target))dimension=UpdateData.GetPlayerDimension(target.Player);
            bool own=ReferenceEquals(actor.Player,target.Player),canStats=own||ReadPermission(actor.Player,"stats");
            var faction=canStats?target.Player.GetFractionMemberData():null;
            int? level=canStats?(int?)target.Character.LVL:null;
            int? adminLevel=own||ReadPermission(actor.Player,"admins")?(int?)target.Rank:null;
            return new{id=target.Id,uuid=target.Uuid,key,name=target.Player.Name.Replace('_',' '),level,adminLevel,
                faction=faction!=null?Manager.GetName(faction.Id):null,dimension,cash,bank,actions};
        }

        private static readonly string[] WeatherNames={"Очень ясно","Ясно","Облачно","Смог","Туман","Пасмурно","Дождь","Гроза","Прояснение","Нейтрально","Снег","Метель","Слабый снег","Зимняя погода","Хэллоуин"};
        private static void Emit(ExtPlayer player,string name,object payload)
        {
            if(player!=null&&player.Exists)Trigger.ClientEvent(player,name,JsonConvert.SerializeObject(payload));
        }
        private static void SnapshotRejected(ExtPlayer actor,string request)=>
            Emit(actor,"client.regal.admin.snapshot",new{request,code="rejected",message="Админ-панель недоступна. Откройте её снова."});
        private static void Result(ExtPlayer actor,string request,string scope,string actionId,string code,string message,string confirmationToken=null)=>
            Emit(actor,"client.regal.admin.result",new{request,scope,actionId,code,message,confirmationToken});

        [RemoteEvent("server.regal.admin.snapshot")]
        public void Snapshot(ExtPlayer actor,string request)
        {
            if(!AdminPanelPolicy.RequestId(request))return;
            try
            {
                lock(Character.Change.Repository.Gate)
                {
                    if(!CurrentActor(actor,out var current)){SnapshotRejected(actor,request);return;}
                    var now=Now();var state=States.GetValue(current.Session,_=>new PanelState());
                    if(now-state.LastSnapshot<650){SnapshotRejected(actor,request);return;}
                    state.LastSnapshot=now;state.Reset(current,now);
                    var live=LivePlayers();
                    var visible=live.Where(p=>Visible(current,p)).OrderBy(p=>p.Id).ToList();
                    bool canPlayers=ReadPermission(actor,"id"),canStaff=ReadPermission(actor,"admins");
                    bool partialPlayers=(canPlayers&&visible.Count>MaxPlayers)||(canStaff&&visible.Count(p=>p.Rank>0)>MaxPlayers);
                    var playerList=canPlayers?visible.Take(MaxPlayers).ToList():new List<PlayerBinding>();
                    var staffList=canStaff?visible.Where(p=>p.Rank>0).Take(MaxPlayers).ToList():new List<PlayerBinding>();
                    var rows=new Dictionary<int,object>();
                    foreach(var p in playerList.Concat(staffList))
                    {
                        if(rows.ContainsKey(p.Uuid))continue;
                        var actions=AdminPanelPolicy.ForTarget(AdminTarget.Player).Where(a=>Permission(actor,a,current.Rank)&&PlayerCapability(current,p,a)).Select(a=>a.Id).ToArray();
                        string key=Guid.NewGuid().ToString("N");state.Players.Add(key,p);
                        rows.Add(p.Uuid,PlayerRow(current,p,key,actions));
                    }
                    var players=playerList.Select(p=>rows[p.Uuid]).ToArray();
                    var staff=staffList.Select(p=>rows[p.Uuid]).ToArray();
                    var vehicleActions=AdminPanelPolicy.ForTarget(AdminTarget.Vehicle).Where(a=>Permission(actor,a,current.Rank)).ToArray();
                    var vehicles=new List<object>();bool partialVehicles=false;
                    if(vehicleActions.Length!=0)
                    {
                        foreach(var v in RAGE.Entities.Vehicles.All.OfType<ExtVehicle>().OrderBy(v=>v.Value))
                        {
                            var binding=BindVehicle(current,v,live);if(binding==null)continue;
                            var actions=vehicleActions.Where(a=>VehicleAvailable(current,binding,a,live)).Select(a=>a.Id).ToArray();
                            if(actions.Length==0)continue;
                            if(vehicles.Count>=MaxVehicles){partialVehicles=true;break;}
                            string key=Guid.NewGuid().ToString("N");state.Vehicles.Add(key,binding);
                            vehicles.Add(new{id=binding.Id,key,model=binding.Asset?.Model??binding.Model,plate=binding.Plate,access=binding.Access.ToString(),actions});
                        }
                    }
                    var globals=AdminPanelPolicy.ForTarget(AdminTarget.Global).Where(a=>Permission(actor,a,current.Rank)&&GlobalCapability(current,a)).Select(a=>a.Id).ToArray();
                    var factions=ReadPermission(actor,"setleader")?Manager.FractionNames.Where(f=>f.Key>0&&Manager.GetFractionData(f.Key)!=null)
                        .Select(f=>new{id=f.Key,name=f.Value}).ToArray():Array.Empty<object>();
                    var weather=globals.Contains("world.weather")?new[]{new{id=-1,name="Автоматически"}}.Concat(WeatherNames.Select((name,id)=>new{id,name})).ToArray():Array.Empty<object>();
                    Emit(actor,"client.regal.admin.snapshot",new{request,code="ready",scope=state.Scope.Token,actor=new{id=current.Id,uuid=current.Uuid,name=actor.Name,rank=current.Rank},
                        players,vehicles,staff,factions,weather,actions=globals,partialPlayers,partialVehicles});
                }
            }
            catch(Exception e){Log.Write($"Snapshot rejected: {e.GetType().Name}",nLog.Type.Error);SnapshotRejected(actor,request);}
        }

        private static string ConfirmationMessage(AdminAction action,PlayerBinding target,VehicleBinding vehicle,AdminArguments arguments)
        {
            string what=target!=null?$"{target.Player.Name} (ID {target.Id})":vehicle!=null?$"{vehicle.Model} (ID {vehicle.Id})":"сервер/свой персонаж";
            // Display only exact validated values, not raw submitted JSON.
            return string.IsNullOrEmpty(arguments.Display)?$"{action.Title}: {what}.":$"{action.Title}: {what}. {arguments.Display}";
        }

        [RemoteEvent("server.regal.admin.close")]
        public void Close(ExtPlayer actor,string scopeToken)
        {
            if(!AdminPanelPolicy.OpaqueToken(scopeToken))return;
            lock(Character.Change.Repository.Gate)
            {
                if(!CurrentActor(actor,out var current)||!States.TryGetValue(current.Session,out var state))return;
                var scope=state.Scope;
                if(scope!=null&&scope.Matches(scopeToken,current.Proof,Now()))state.Invalidate();
            }
        }

        [RemoteEvent("server.regal.admin.action")]
        public void Action(ExtPlayer actor,string request,string scopeToken,string actionId,string targetKey,string argsJson,string confirmationToken)
        {
            if(!AdminPanelPolicy.RequestId(request)||!AdminPanelPolicy.OpaqueToken(scopeToken)||
                !AdminPanelPolicy.TryGet(actionId,out var action)||targetKey==null||confirmationToken==null||
                targetKey.Length>32||confirmationToken.Length>32||!AdminPanelPolicy.TryArguments(action,argsJson,out var arguments))
            {
                if(AdminPanelPolicy.RequestId(request))
                    Result(actor,request,AdminPanelPolicy.OpaqueToken(scopeToken)?scopeToken:"",actionId!=null&&actionId.Length<=40?actionId:"","rejected","Некорректный запрос.");
                return;
            }
            try
            {
                lock(Character.Change.Repository.Gate)
                {
                    if(!CurrentActor(actor,out var current)||!States.TryGetValue(current.Session,out var state))
                    {Result(actor,request,scopeToken,actionId,"rejected","Админ-панель недоступна.");return;}
                    var scope=state.Scope;var now=Now();
                    if(scope==null||state.Actor==null||state.Actor.Rank!=current.Rank||!scope.Matches(scopeToken,current.Proof,now)||
                        !Permission(actor,action,current.Rank))
                    {Result(actor,request,scopeToken,actionId,"rejected","Список устарел или права изменились.");return;}
                    if(now-state.LastAction<125){Result(actor,request,scopeToken,actionId,"rejected","Повторите через несколько секунд.");return;}
                    state.LastAction=now;
                    PlayerBinding target=null;VehicleBinding vehicle=null;
                    switch(action.Target)
                    {
                        case AdminTarget.Player:
                            if(!AdminPanelPolicy.OpaqueToken(targetKey)||!state.Players.TryGetValue(targetKey,out var selected)||
                                (target=CurrentTarget(current,selected))==null||!PlayerCapability(current,target,action))
                            {Result(actor,request,scopeToken,actionId,"rejected","Игрок недоступен или изменился.");return;}
                            break;
                        case AdminTarget.Vehicle:
                            var live=LivePlayers();
                            if(!AdminPanelPolicy.OpaqueToken(targetKey)||!state.Vehicles.TryGetValue(targetKey,out var selectedVehicle)||
                                (vehicle=CurrentVehicle(current,selectedVehicle,live))==null||!VehicleAvailable(current,vehicle,action,live))
                            {Result(actor,request,scopeToken,actionId,"rejected","Транспорт недоступен или изменился.");return;}
                            break;
                        default:
                            if(targetKey!=""||!GlobalCapability(current,action))
                            {Result(actor,request,scopeToken,actionId,"rejected","Действие недоступно.");return;}
                            break;
                    }
                    if(!ExactArguments(current,target,action,arguments))
                    {Result(actor,request,scopeToken,actionId,"rejected","Параметры недоступны.");return;}
                    if(action.Confirmation)
                    {
                        if(confirmationToken=="")
                        {
                            string token=scope.Issue(action.Id,targetKey,arguments.Canonical,now);
                            if(token==null){Result(actor,request,scopeToken,actionId,"rejected","Срок действия панели истёк.");return;}
                            Result(actor,request,scopeToken,actionId,"confirmation",ConfirmationMessage(action,target,vehicle,arguments),token);return;
                        }
                        if(!AdminPanelPolicy.OpaqueToken(confirmationToken)||!scope.Consume(confirmationToken,action.Id,targetKey,arguments.Canonical,now))
                        {Result(actor,request,scopeToken,actionId,"rejected","Подтверждение истекло или не совпадает.");return;}
                    }
                    else if(confirmationToken!="")
                    {Result(actor,request,scopeToken,actionId,"rejected","Некорректное подтверждение.");return;}
                    // Dynamic permission was rechecked above; legacy handlers
                    // recheck their own permissions and keep their actual logs,
                    // punishment limits and notifications. No fabricated success.
                    var targetPlayer=target?.Player;
                    GameLog.Admin(actor.Name,$"panel.dispatch({action.Id},{arguments.Display})",
                        targetPlayer?.Name??(vehicle!=null?$"vehicle {vehicle.Id} ({vehicle.Plate})":"self/world"));
                    if(action.Id=="player.stats")
                    {
                        // Existing profile projection, redacted for the new
                        // read-only F2-style statistics route. Never open or
                        // load another player's inventory through F6.
                        if(!Chars.Repository.TryPublishAdminPanelStats(actor,targetPlayer))
                        {Result(actor,request,scopeToken,actionId,"rejected","Статистика недоступна.");return;}
                        state.Invalidate();
                        Trigger.ClientEvent(actor,"client.regal.admin.uiClose",scopeToken);
                        Trigger.ClientEvent(actor,"client.regal.admin.openStats",target.Uuid);
                    }
                    else Dispatch(actor,targetPlayer,vehicle,action,arguments);
                    Result(actor,request,scopeToken,actionId,"dispatched","Действие передано игровой системе. Проверьте её уведомления.");
                }
            }
            catch(Exception e){Log.Write($"Action failed: {e.GetType().Name}",nLog.Type.Error);Result(actor,request,scopeToken,actionId,"rejected","Не удалось выполнить действие. Не повторяйте без проверки состояния.");}
        }

        // Explicit server-side dispatch; no chat command parser, reflection or
        // interpreted command name. Direct helpers are only reached after both
        // exact entity/session and dynamic permission verification.
        private static void Dispatch(ExtPlayer actor,ExtPlayer target,VehicleBinding vehicle,AdminAction action,AdminArguments arguments)
        {
            switch(action.Id)
            {
                case "player.spectate":Commands.CMD_spectateMode(actor,target.Value);break;
                case "player.teleportTo":Commands.CMD_teleport(actor,target.Value);break;
                case "player.teleportHere":Admin.teleportTargetToPlayer(actor,target);break;
                case "player.property":Commands.CMD_checkProperety(actor,target.Value);break;
                case "player.freeze":Admin.freezeTarget(actor,target);break;
                case "player.unfreeze":Admin.unFreezeTarget(actor,target);break;
                case "player.mute":Admin.mutePlayer(actor,target,arguments.Int("minutes"),arguments.Text("reason"));break;
                case "player.unmute":Admin.unmutePlayer(actor,target);break; // wrapper permission already enforced
                case "player.kick":Admin.kickPlayer(actor,target,arguments.Text("reason"),false);break;
                case "player.jail":Admin.sendPlayerToDemorgan(actor,target,arguments.Int("minutes"),arguments.Text("reason"));break;
                case "player.unjail":Admin.releasePlayerFromDemorgan(actor,target);break;
                case "player.warn":Admin.warnPlayer(actor,target,arguments.Text("reason"));break;
                case "player.unwarn":Commands.CMD_unwarn(actor,target.Value);break;
                case "player.ban":Admin.banPlayer(actor,target,arguments.Int("days"),arguments.Text("reason"));break;
                case "player.health":Admin.healTarget(actor,target,arguments.Int("hp"));break;
                case "player.revive":Admin.reviveTarget(actor,target);break;
                case "player.checkMoney":Admin.checkMoney(actor,target);break;
                case "player.checkWanted":Commands.CMD_checkwanted(actor,target.Value);break;
                case "player.checkDim":Commands.CMD_checkDim(actor,target.Value);break;
                case "player.punishmentInfo":Commands.CMD_pcheckPrisonTime(actor,target.Value);break;
                case "vehicle.repair":Commands.CMD_fixcarID(actor,vehicle.Id);break;
                case "vehicle.flip":Commands.CMD_flipveh(actor,vehicle.Id);break;
                case "vehicle.teleportTo":Commands.CMD_tpTocar(actor,vehicle.Id);break;
                case "vehicle.teleportHere":Commands.CMD_Metpcar(actor,vehicle.Id);break;
                case "vehicle.respawn":Commands.CMD_respawnCarID(actor,vehicle.Id);break;
                case "vehicle.deleteAdmin":Commands.CMD_deleteVehByID(actor,vehicle.Id);break;
                case "vehicle.createAdmin":Commands.CMD_createVehicle(actor,arguments.Text("model"),arguments.Int("primaryColor"),arguments.Int("secondaryColor"));break;
                case "world.weather":Commands.CMD_setWeather(actor,arguments.Int("id"));break;
                case "world.time":Commands.CMD_setTime(actor,(short)arguments.Int("hour"),(short)arguments.Int("minute"),(short)arguments.Int("second"));break;
                case "world.lights":Commands.CMD_setWeather(actor,arguments.Bool("enabled"));break;
                case "faction.setLeader":Admin.setFracLeader(actor,target,arguments.Int("id"));break;
                case "faction.removeLeader":Admin.delFracLeader(actor,target);break;
                case "faction.removeMember":Admin.delFrac(actor,target);break;
                case "faction.removeJob":Admin.delJob(actor,target);break;
                // Exact player helper, never ambiguous player ID / bank ID command.
                case "economy.giveCash":Admin.giveMoney(actor,target,arguments.Int("amount"));break;
                case "economy.giveRB":Admin.sendRedbucks(actor,target,arguments.Int("amount"));break;
                case "economy.giveVIP":Admin.setPlayerVipLvl(actor,target,arguments.Int("rank"),(ushort)arguments.Int("days"));break;
                case "admin.grant":Admin.setPlayerAdminGroup(actor,target);break;
                case "admin.revoke":Admin.delPlayerAdminGroup(actor,target);break;
                case "admin.rank":Admin.setPlayerAdminRank(actor,target,arguments.Int("rank"));break;
                case "admin.stopSpectate":Commands.CMD_unspectateMode(actor);break;
                case "admin.selfHeal":Commands.CMD_adminHeal(actor);break;
                case "admin.toggleGodmode":Commands.CMD_enableGodmode(actor);break;
                default:throw new InvalidOperationException("Unknown approved admin action.");
            }
        }
    }
}
