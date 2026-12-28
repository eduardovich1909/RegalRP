using System;
using System.Collections.Generic;
using System.Linq;
using NeptuneEvo.Character;
using Newtonsoft.Json;
using GTANetworkAPI;
using Localization;
using NeptuneEvo.Handles;

using NeptuneEvo.Players;
using NeptuneEvo.Functions;
using NeptuneEvo.Quests;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    class SafeZones : Script
    {
        private static readonly nLog Log = new nLog("Core.SafeZones");

        private static readonly HashSet<int> GreenZoneDisabled=new HashSet<int>();
        private static readonly object PolicyGate=new object();
        private static int PolicyVersion;
        
        public enum ZoneName
        {
            lspd = 1,
            MafiaGame2 = 2,
            MafiaGame1 = 3,
            Ticket = 4,
            EMS = 5,
            EMSpark = 6,
            Bloods = 7,
            Families = 8,
            MG13 = 9,
            Ballas = 10,
            LCN = 11,
            PDPARK = 12,
            YAK = 13,
            Cityhall = 14,
            ArmenianPark = 15,
            AM = 16,
            RM = 17,
            Agency = 18,
            Tequila = 19,
            ByVitalya = 20,
            Sheriffs2 = 21,
            Sheriffs = 22,
            govfib = 23,
            Court = 24,
            Iglesia = 25,
            SaleTrees = 26,
            SaleOres = 27,
            GovMine = 29,
            Tent2 = 30,
            TentBeach = 31,
            BySource3 = 32,
            BySource2 = 33,
            BySource1 = 34,
            kazikulica = 35,
            lesnik3 = 37,
            lesnik = 38,
            bagama = 39,
            vanilla = 40,
            lesnik2 = 41,
            lesnik4 = 42,
            lesink5 = 43,
            lesnik6 = 44,
            mine4 = 45,
            mine3 = 46,
            mine2 = 47,
            mine1 = 48,
            govmineold = 49,
            lsnews = 50,
            questems2 = 51,
            questems = 52,
            eventsarena = 53,
            DonateShopNew = 54,
            BUS1 = 55,
            MatWarZone = 56,
            Spawn = 57,
            Organization = 58,
            authschool = 59,
            TAXI = 60,
            Hotel3 = 61,
            Hotel2 = 62,
            Hotel1 = 63,
            electric = 64,
            automech = 65,
            collector = 66,
            trucker = 67,
            gopostal = 68,
            kazikinside = 69,
            vagos = 70,
            new1 = 71,
            newarena = 80

        }

        private static bool Current(ExtPlayer player)=>player!=null&&player.Exists&&player.GetSessionData()?.IsConnect==true&&
            player.GetCharacterData()?.IsSpawned==true&&ReferenceEquals(Main.GetPlayerByUUID(player.GetUUID()),player);
        public static bool Contains(ExtPlayer player,ZoneName zone)=>Current(player)&&
            SafeZoneGeometry.Contains((int)zone,player.Position.X,player.Position.Y,player.Position.Z,player.Dimension);
        public static bool Any(ExtPlayer player)=>Current(player)&&SafeZoneGeometry.Any(player.Position.X,player.Position.Y,player.Position.Z,player.Dimension);
        public static bool Contains(ExtVehicle vehicle,ZoneName zone)=>vehicle!=null&&vehicle.Exists&&
            SafeZoneGeometry.Contains((int)zone,vehicle.Position.X,vehicle.Position.Y,vehicle.Position.Z,vehicle.Dimension);
        public static bool Any(ExtVehicle vehicle)=>vehicle!=null&&vehicle.Exists&&
            SafeZoneGeometry.Any(vehicle.Position.X,vehicle.Position.Y,vehicle.Position.Z,vehicle.Dimension);
        public static bool EnabledAt(Vector3 position,uint dimension)
        {
            if(position==null)return false;
            var ids=SafeZoneGeometry.Containing(position.X,position.Y,position.Z,dimension);
            lock(PolicyGate)return ids.Any(id=>!GreenZoneDisabled.Contains(id));
        }
        public static bool DamageRestricted(ExtPlayer player)=>Current(player)&&!player.GetSessionData().WarData.IsWarZone&&EnabledAt(player.Position,player.Dimension);
        // Geometry is evaluated immediately at every sensitive service boundary.
        // This cache is exclusively for the UI, timed protection and physical entry quests.
        private static bool RefreshPlayer(ExtPlayer player,long now,HashSet<int> disabled,int version)
        {
            var session=player?.GetSessionData();if(session==null)return false;
            var character=player.GetCharacterData();
            var state=session.SafeZoneState;
            bool valid=Current(player)&&!Admin.IsServerStoping;
            var ids=valid?SafeZoneGeometry.Containing(player.Position.X,player.Position.Y,player.Position.Z,player.Dimension):Array.Empty<int>();
            state.Observe(valid?character:null,now,ids,disabled,session.WarData.IsWarZone,valid&&character.IsAlive&&!session.DeathData.IsDying&&!session.DeathData.InDeath&&character.AdminLVL==0);
            if(!session.IsConnect||!player.Exists)return false;
            var entered=state.Entered;
            try
            {
                if(state.PolicyVersion!=version)
                {
                    Trigger.ClientEvent(player,"safeZonePolicy",JsonConvert.SerializeObject(disabled.OrderBy(x=>x)));
                    state.PolicyVersion=version;
                }
                if(state.Changed||!state.Published)
                {
                    state.Published=false;
                    player.SetSharedData("SZ",state.Protected);
                    Trigger.ClientEvent(player,"safeZone",state.Present);
                    Trigger.ClientEvent(player,"safeZoneProtection",state.Protected);
                    state.Published=true;
                }
            }
            catch(Exception e)
            {
                state.Published=false;
                Log.Write($"Zone presentation failed: {e.GetType().Name}",nLog.Type.Error);
            }
            // Only a new physical entry into the canonical polygon can advance
            // these quests, regardless of temporary combat disable/war.
            if(valid&&ReferenceEquals(player.GetSessionData(),session)&&ReferenceEquals(player.GetCharacterData(),character))
            {
                try
                {
                    if(entered.Contains((int)ZoneName.EMS))
                        qMain.UpdateQuestsStage(player,Zdobich.QuestName,(int)zdobich_quests.Stage31,1,isUpdateHud:true);
                    if(entered.Contains((int)ZoneName.lspd))
                        qMain.UpdateQuestsStage(player,Zdobich.QuestName,(int)zdobich_quests.Stage33,1,isUpdateHud:true);
                }
                catch(Exception e){Log.Write($"Zone entry quest failed: {e.GetType().Name}",nLog.Type.Error);}
            }
            return state.Protected;
        }
        public static bool HasProtection(ExtPlayer player)
        {
            if(!Current(player))return false;
            HashSet<int> disabled;int version;
            lock(PolicyGate){disabled=new HashSet<int>(GreenZoneDisabled);version=PolicyVersion;}
            try{return RefreshPlayer(player,Environment.TickCount64,disabled,version);}
            catch(Exception e){Log.Write($"Zone refresh failed: {e.GetType().Name}",nLog.Type.Error);return false;}
        }
        public static void Tick()
        {
            if(!Main.IsReady||Admin.IsServerStoping)return;
            HashSet<int> disabled;int version;
            lock(PolicyGate){disabled=new HashSet<int>(GreenZoneDisabled);version=PolicyVersion;}
            long now=Environment.TickCount64;
            foreach(var player in NeptuneEvo.Character.Repository.GetPlayers())
                try{RefreshPlayer(player,now,disabled,version);}
                catch(Exception e){Log.Write($"Zone tick failed: {e.GetType().Name}",nLog.Type.Error);}
        }
        // Legacy client events are deliberately inert; client-supplied zone IDs
        // and invulnerability booleans can neither enter a zone nor advance quests.
        [RemoteEvent("IsSafeZone")]
        public void LegacyProtectionHint(ExtPlayer player,bool toggled){}
        [RemoteEvent("inGreenZone")]
        public void InSafeZone(ExtPlayer player,int index){}
        [RemoteEvent("outGreenZone")]
        public void OutSafeZone(ExtPlayer player,int index){}

        [Command(AdminCommands.Szstate)]
        public static void CMD_SZState(ExtPlayer player,int sz)
        {
            try
            {
                if(!CommandsAccess.CanUseCmd(player,AdminCommands.Szstate))return;
                bool enable;
                lock(PolicyGate)enable=GreenZoneDisabled.Contains(sz);
                ChangeDamageState(sz,enable);
                Trigger.SendToAdmins(2,$"{Chars.Models.ChatColors.StrongOrange}[A] {player.Name} ({player.Value}) {(enable?"включил защиту":"отключил защиту")} в зоне #{sz}");
            }
            catch(Exception e){Log.Write($"Zone state command: {e.GetType().Name}");}
        }
        public static void ChangeDamageState(int sz,bool state)
        {
            // The existing war scripts also use this path. Update the policy
            // before the next refresh rather than mutating only the client's HUD.
            lock(PolicyGate)
            {
                bool changed=state?GreenZoneDisabled.Remove(sz):GreenZoneDisabled.Add(sz);
                if(changed)unchecked{PolicyVersion++;}
            }
        }
    }
}
