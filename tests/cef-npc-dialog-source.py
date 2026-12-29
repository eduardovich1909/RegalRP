"""Fast source contract; cef-npc-dialog-smoke.py covers runtime interactions."""
from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
view=(root/'src_cef/src/views/quests/dialog/index.svelte').read_text()
template=view.split('</script>',1)[1]
assert 'sliderbigicon' not in template, 'obsolete circular dialog graphic still renders'
assert template.count('class="npc-dialog__message"')==1, 'one canonical dialogue message region required'
assert 'titleData [titleData.length - 1]' not in template, 'duplicate current text still renders'
assert '<button' in template, 'native focusable response/close buttons required'
for event in ['client.quest.take','client.quest.close','client.quest.perform','client.quest.action','sounds.playQuest','sounds.stopQuest']:
    assert event in view, f'original event missing: {event}'
print('PASS one NPC message, native controls, preserved event names')
