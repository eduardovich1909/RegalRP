from pathlib import Path
root=Path(__file__).resolve().parents[1]
read=lambda p:(root/p).read_text()
bind=read('src_client/player/bind.js')
assert 'function: "RegalAdminOpen"' in bind
native=read('src_client/admin/regal-panel.js')
assert 'server.regal.admin.snapshot' in native and 'server.regal.admin.action' in native
assert 'client.regal.admin.snapshot' in native and 'client.regal.admin.result' in native
assert "client.character.selection.accepted" in native and "global.regalUiActor" in native
ui=read('src_cef/src/views/player/admin/index.svelte')
assert 'confirmationToken' in ui and 'targetKey' in ui and 'snapshot.actions' in ui
assert 'Репорты' not in ui
print('PASS F6 native authorization, stable snapshot and confirmation routes')

# UI and actual server capabilities must stay in strict parity; no preview-only actions.
import re
policy=read('dotnet/resources/NeptuneEvo/Players/AdminPanel/AdminPanelPolicy.cs')
actual=set(re.findall(r'new AdminAction\("([^"\n]+)"',policy))
frontend=set(re.findall(r"'((?:player|vehicle|economy|world|faction|admin)\.[a-zA-Z]+)'",ui))
assert frontend==actual, (frontend-actual,actual-frontend)
print(f'PASS exact capability set parity: {len(actual)} real actions')
