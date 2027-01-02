"""Server command contract: no teleport mutation without capture-side authorization."""
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'dotnet/resources/NeptuneEvo/Fractions/GangCapture.cs'


class CaptureTeleportContract(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        source = SOURCE.read_text(encoding='utf-8-sig')
        cls.command = source.split('public static void CMD_tpcapture(ExtPlayer player)', 1)[1].split('public static void LoadBlips', 1)[0]

    def test_denies_missing_war_and_uninvolved_fraction_before_mutation(self):
        self.assertRegex(self.command, r'\.FirstOrDefault\(w\s*=>\s*w\.Type\s*==\s*WarType\.Gangs\)\s*;')
        guard = re.search(r'if\s*\(war\s*==\s*null\s*\|\|\s*\(fracId\s*!=\s*war\.ProtectingId\s*&&\s*fracId\s*!=\s*war\.AttackingId\)\)\s*return\s*;', self.command)
        self.assertIsNotNone(guard, 'Missing unconditional early return for a missing war or a third faction')
        for name in ('sessionData.PositionCaptureOrBizwar', 'player.Position =', 'sessionData.UsedTPOnCaptureOrBizwar = 1;'):
            self.assertLess(guard.end(), self.command.index(name), name)
        war_lookup = self.command.index('.FirstOrDefault')
        self.assertLess(war_lookup, guard.start())

    def test_existing_character_and_repeat_teleport_gates_remain(self):
        mutation = self.command.index('sessionData.PositionCaptureOrBizwar')
        for marker in ('if (sessionData == null) return;', 'if (characterData == null) return;',
                       'if (characterData.IsBannedCrime == true)', 'if (sessionData.CuffedData.Cuffed)',
                       'if (sessionData.DeathData.InDeath)', 'if (Main.IHaveDemorgan(player, true)) return;',
                       'if (!player.IsFractionAccess(RankToAccess.CaptureJoin)) return;',
                       'if (sessionData.UsedTPOnCaptureOrBizwar == 1)',
                       'if (sessionData.UsedTPOnCaptureOrBizwar == 2)', 'if (sessionData.WarData.IsWarZone)'):
            self.assertIn(marker, self.command)
            self.assertLess(self.command.index(marker), mutation, marker)

    def test_existing_attacker_and_defender_destinations_retained(self):
        self.assertIn('if (fracId != war.ProtectingId)', self.command)
        self.assertIn('player.Position = war.Position;', self.command)
        self.assertIn('player.Position = nearestCaptureCoord;', self.command)
        self.assertEqual(self.command.count('sessionData.UsedTPOnCaptureOrBizwar = 1;'), 2)


if __name__ == '__main__':
    unittest.main()
