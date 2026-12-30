import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import vm from 'node:vm';
const read=p=>fs.readFileSync(new URL('../'+p,import.meta.url),'utf8');

test('quest snapshots and selected actor are passed as data, not interpolated code',()=>{
 const source=read('src_client/player/npc_dialogs.js');
 const handlers=new Map(),values=[];
 const window={questStore:{init:x=>values.push(['init',JSON.parse(x)]),selectQuest:x=>values.push(['selected',x])}};
 const sandbox={pendingStarterRoute:7,questNameToPeds:{},window,gm:{events:{add:(name,fn)=>handlers.set(name,fn)}},mp:{gui:{emmit:code=>vm.runInNewContext(code,{window})},peds:{forEach:()=>{}}}};
 vm.runInNewContext(source.slice(source.indexOf('let StartQuest = null;'),source.indexOf('let isQuestOpen = false;')),sandbox);
 vm.runInNewContext(source.slice(source.indexOf("gm.events.add('client.quest.selectedQuest'"),source.indexOf('const colors = [255, 255, 255, 255];')),sandbox);
 const fixture=[{ActorName:"npc_a'b",Line:2,Stage:1}];
 handlers.get('client.questStore.init')(JSON.stringify(fixture));
 handlers.get('client.quest.selectedQuest')("npc_a'b");
 assert.deepEqual(values,[['init',fixture],['selected',"npc_a'b"]]);
 assert.equal(sandbox.pendingStarterRoute,0);
});
test('pin and admin skip affect only the exact active selected target',()=>{
 const q=read('dotnet/resources/NeptuneEvo/Quests/qMain.cs');
 const pin=q.slice(q.indexOf('public static void SelectQuest(ExtPlayer'),q.indexOf('[Command(AdminCommands.SkipQuest)]'));
 const skip=q.slice(q.indexOf('public static void SkipQuest(ExtPlayer'));
 assert.match(pin,/QuestSelection\.FindActive/);
 assert.match(pin,/GetPlayerByUUID/);
 assert.match(pin,/client\.quest\.selectedQuest/);
 assert.match(skip,/CommandsAccess\.CanUseCmd\(player, AdminCommands\.SkipQuest\)/);
 assert.match(skip,/QuestSelection\.TryMarkComplete\(targetCharacterData\.QuestsData/);
 assert.match(skip,/InitQuests\(target, targetCharacterData\.QuestsData\)/);
 assert.doesNotMatch(skip,/UpdateQuests(?:Stage|Complete)\(player,/);
 assert.match(skip,/Core\.Admin\.AdminLog/);
 assert.match(q,/QuestSelection\.Normalize\(characterData\.QuestsData, characterData\.SelectedQuest\)/);
});
