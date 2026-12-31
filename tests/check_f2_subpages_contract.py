from pathlib import Path
root=Path(__file__).resolve().parents[1]
menu=root/'src_cef/src/views/player/menu'
elements=menu/'elements'
for name,classes in {
    'quests':['regal-quest-layout','regal-quest-progress','regal-quest-action','regal-quest-reward-art'],
    'rewardslist':['regal-reward-grid','regal-calendar-day','regal-calendar-weekly','regal-calendar-claim'],
    'settings':['regal-settings-layout','selectedCategory'],
}.items():
    p=elements/name
    text='\n'.join(f.read_text() for f in p.rglob('*.svelte'))
    for c in classes: assert c in text, f'{name}: missing {c}'
    assert (p/'regal.css').is_file(), f'{name}: separate stylesheet missing'
shell=(menu/'index.svelte').read_text()
assert 'Разделы настроек' in shell and 'selectedCategory={settingsTab}' in shell
assert 'regal-settings-tabs' not in (elements/'settings/index.svelte').read_text()
assert 'Бонусы за пополнение' not in (elements/'rewardslist/index.svelte').read_text()
license=(elements/'license-icon.svelte').read_text()
assert all(f'index==={i}' in license for i in range(9))
assert '<LicenseIcon {index}/>' in (elements/'stats.svelte').read_text()
quest=(elements/'quests/index.svelte').read_text()
assert 'padStart(2' not in quest and '<circle cx="12" cy="12" r="7"/>' in quest
server=(root/'dotnet/resources/NeptuneEvo/Events/EverydayAward.cs').read_text()
assert 'DailyRewardCalendarRules.Project' in server
assert 'DailyRewardCalendarRules.IsCalendarSlot(slotId)' in server
assert 'DailyRewardCalendarRules.Status(slotId' in server
assert 'CalendarLegacyProjection' in server
assert 'OnTakeDonate' in server and 'OnDonateList' in server
print('PASS independent F2 licenses, calendar redaction/claim bounds, quests, settings sidebar, and retained donation contract')
