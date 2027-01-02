from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text()
hud=read('src_client/player/hud.js')
assert "['alert', 'error', 'success', 'information', 'warning']" in hud
chat=read('src_cef/src/views/player/hudevo/elements/chat.svelte')
assert '<Enter />' in chat and chat.index('<Enter />') < chat.index('class="hudevo__chat"')
notice=read('src_cef/src/views/player/hudevo/elements/notification/index.svelte')
for kind in ('alert','error','success','information','warning'):
    assert kind in notice
assert '{@html notification.elements}' in notice
print('PASS semantically distinct types, interaction before chat, structured notice preserved')
