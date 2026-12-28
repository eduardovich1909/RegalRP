import pathlib
import re
import unittest

ROOT=pathlib.Path(__file__).resolve().parents[1]
def read(path):return (ROOT/path).read_text(encoding='utf-8-sig')
CS='dotnet/resources/NeptuneEvo/'
class ProgressionContract(unittest.TestCase):
    def test_exp_and_admin_share_rule_and_exact_character_lock(self):
        update=read(CS+'Chars/UpdateData.cs')
        self.assertIn('ProgressionRules.Grant(previousLevel, characterData.EXP, value)',update)
        self.assertIn('ProgressionRules.AdjustExperience(previousLevel, characterData.EXP, value)',update)
        self.assertIn('ProgressionRules.AdjustLevel(previousLevel, characterData.EXP, value)',update)
        self.assertIn('lock (characterData)',update)
        self.assertIn('characterData.PurchaseProgressUncertain',update)
        self.assertIn('ReferenceEquals(player.GetCharacterData(), characterData)',update)
        self.assertIn('ReferenceEquals(player.GetSessionData(), sessionData)',update)
        self.assertIn('characterData.LVL = progress.level;',update)
        self.assertIn('characterData.EXP = progress.exp;',update)
        cmd=read(CS+'Core/Commands.cs')
        self.assertIn('UpdateData.AdminExperience(target, exp)',cmd)
        self.assertIn('UpdateData.Level(target, lvl)',cmd)
        self.assertNotRegex(cmd,r'targetCharacterData\.(?:EXP|LVL)\s*\+=')
    def test_durable_case_package_use_same_formula_and_current_notification(self):
        pkg=read(CS+'Database/PackageStore.cs')
        self.assertIn('ProgressionRules.Grant(level, exp, grant)',pkg)
        self.assertIn('progress=Progress(level,exp,def.Exp)',pkg)
        self.assertIn('PackageStore.Progress(level,exp,p.Amount)',read(CS+'Database/CaseRewardStore.cs'))
        money=read(CS+'Database/Models/Money.cs')
        self.assertEqual(money.count('Chars.UpdateData.PublishDurableProgress(player,account,character,session,previousLevel);'),2)
        update=read(CS+'Chars/UpdateData.cs')
        durable=update[update.index('internal static void PublishDurableProgress'):update.index('private static void PublishProgress')]
        self.assertIn('lock (character)',durable)
        self.assertIn('ReferenceEquals(player.GetCharacterData(), character)',durable)
        self.assertIn('character.LVL, character.EXP',durable)
    def test_crossed_level_boundaries_not_only_one_level(self):
        update=read(CS+'Chars/UpdateData.cs')
        self.assertIn('(previousLevel == 0) != (level == 0)',update)
        self.assertIn('(previousLevel <= 5) != (level <= 5)',update)
        self.assertIn('level >= 100 && level <= 149',update)
    def test_all_hud_views_use_display_helper(self):
        for path in ('hudevo/elements/level.svelte','menu/elements/stats.svelte',
                     'newauthentication/chars/list/createdByChar.svelte'):
            s=read('src_cef/src/views/player/'+path)
            self.assertIn('api/progression.mjs',s)
            self.assertNotRegex(s,r'3\s*\+[^\n]*?\*\s*3')
    def test_salary_timing_and_explicit_rewards_remain_separate_stage(self):
        main=read(CS+'Main.cs')
        self.assertNotIn('1 * Group.GroupEXP[foreachAccountData.VipLvl] * ServerSettings.ExpMultiplier',main)
        self.assertIn('Trigger.ClientEvent(foreachPlayer, "payday.salary", payment)',main)
        self.assertIn('foreachCharacterData.LastHourMin < 15',main)
        self.assertIn('World.PayDayBonus.Repository.AddBonus(foreachPlayer)',main)
        self.assertIn('UpdateData.Exp(player, 1)',read(CS+'Quests/Main/Zdobich.cs'))
        self.assertIn('Trigger.ClientEvent(player, "payday", exp, level, salary)',read(CS+'Chars/UpdateData.cs'))

if __name__=='__main__':unittest.main()
