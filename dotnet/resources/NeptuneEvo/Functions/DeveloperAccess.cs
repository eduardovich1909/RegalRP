using System;
using NeptuneEvo.Handles;
using NeptuneEvo.Character;

namespace NeptuneEvo.Functions
{
    internal static class DeveloperAccess
    {
        public static bool CanUse(ExtPlayer player)
        {
            var data = player?.GetCharacterData();
            return data != null && SecurityRules.IsDevAllowed(
                string.Equals(Environment.GetEnvironmentVariable("REGAL_ENABLE_DEV_COMMANDS"), "1", StringComparison.Ordinal),
                Main.ServerNumber, data.AdminLVL);
        }
    }
}
