using System;
using GTANetworkAPI;
using NeptuneEvo.Handles;
using NeptuneEvo.Players;
using NeptuneEvo.Character;
using NeptuneEvo.Chars;
using NeptuneEvo.Functions;
using Redage.SDK;

namespace NeptuneEvo.Core
{
    // Owner-level diagnostic only: start a bounded local observation on the
    // administrator's current vehicle. No physics, input, economy or DB writes.
    public class VehicleHandlingDiagnostics : Script
    {
        [Command("handlingtest")]
        public static void HandlingTest(ExtPlayer player, string mode)
        {
            if (player == null || !player.Exists) return;
            var character = player.GetCharacterData();
            var session = player.GetSessionData();
            if (character == null || session == null || !session.IsConnect ||
                !character.IsSpawned || !character.IsAlive || character.AdminLVL < 10 ||
                session.Name != player.Name ||
                !ReferenceEquals(Main.GetPlayerByUUID(character.UUID), player)) return;

            mode = (mode ?? string.Empty).Trim().ToLowerInvariant();
            if (mode == "stop")
            {
                Trigger.ClientEvent(player, "client.regal.handling.probe", "stop");
                return;
            }
            if (mode != "accel" && mode != "brake" && mode != "snapshot")
            {
                Trigger.SendChatMessage(player, "Использование: /handlingtest accel | brake | snapshot | stop");
                return;
            }
            if (player.Health <= 0 || !player.IsInVehicle || player.Vehicle == null ||
                !player.Vehicle.Exists || player.VehicleSeat != (int)VehicleSeat.Driver ||
                player.Dimension != player.Vehicle.Dimension || session.DeathData.InDeath ||
                session.DeathData.IsDying || session.CuffedData.Cuffed || session.CreatorData.Inside)
            {
                Trigger.SendChatMessage(player, "Для замера нужно быть за рулём исправного автомобиля.");
                return;
            }
            Trigger.ClientEvent(player, "client.regal.handling.probe", mode == "snapshot" ? "snapshot" : (mode == "accel" ? "acceleration" : "braking"));
        }
    }
}
