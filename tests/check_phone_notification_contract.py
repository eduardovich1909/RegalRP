"""Reserved identity, local-only notification assets, safe text and actual sender bridge."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
def read(path):return (root/path).read_text(encoding='utf-8-sig')
base='dotnet/resources/NeptuneEvo/Players/Phone/'
enum=read(base+'Messages/Models/DefaultNumber.cs')
shared=read('shared/phone-integrity.cjs')
ids={int(i) for i in re.findall(r'\b\w+\s*=\s*(\d+)',enum)}
canonical={int(i) for i in re.findall(r'\b(\d+):\[',shared)}
assert ids==canonical and len(ids)==15
contacts=read(base+'Contacts/Repository.cs')
assert 'number <= 999_999_999' in contacts
assert 'Enum.IsDefined(typeof(Messages.Models.DefaultNumber), number)' in contacts
for method in ('AddContact','UpdateContact','DeleteContact'):
    block=contacts.split('public static void '+method,1)[1]
    guard='!ValidNumber(number)' if method=='DeleteContact' else '!ValidContact(number, name, avatar)'
    assert block.index(guard)<block.index('player.GetCharacterData()')
    if method!='DeleteContact':assert block.index(guard)<block.index('BattlePass.Repository.UpdateReward')
debug=read(base+'Events.cs')
assert debug.index('DeveloperAccess.CanUse(player)')<debug.index('Trigger.ClientEvent')
assert '"[Тест] " + text' in debug
ui=read('src_cef/src/views/player/hudevo/phonenew/notification.svelte')
assert '{@html' not in ui and '{phoneNotification.Text}' in ui and 'pointer-events:none' in ui
assert 'canonical?.Avatar||localAvatarPath(data.Avatar)' in read('src_cef/src/api/phone-integrity.mjs')
msg=read('src_client/phone/message.js')
assert "makePhoneEventCode('messageInit'" in msg and "makePhoneEventCode('msgAdd'" in msg and "makePhoneEventCode('updMsgStatus'" in msg
assert "mp.gui.emmit(`window.listernEvent ('msgAdd'" not in msg
assert 'item[3], item[0], item[5]' in msg
assert 'requestPhoneEvent("client.phone.notify.ready")' in read('src_cef/src/views/player/hudevo/index.svelte')
assert "gm.events.add('client.phone.notify.ready'" in read('src_client/phone/notify.js')
print('PASS exact 15 canonical server IDs, contact guards before reward/writer, authorized debug, plain text/UI and safe message bridge')
