import { writable } from 'svelte/store';
import { getQuest } from 'json/quests/quests.js';
import { executeClient } from 'api/rage';
import { projectQuestSnapshot } from './quest-projection.mjs';

window.questStore = {};

export const storeQuests = writable([]);
export const selectQuest = writable("");
window.questStore.reset=()=>{storeQuests.set([]);selectQuest.set("");executeClient("client.quest.selectQuest.Clear");};

window.questStore.init = (json) => {
    let value;
    try { value = JSON.parse(json); } catch (_) { value = []; }
    const snapshot = projectQuestSnapshot(value, getQuest);
    // One rebuild per server snapshot, including an empty one, independent
    // of whether the HUD or F2 is currently mounted/visible.
    executeClient('client.quest.selectQuest.Clear');
    for (const entry of snapshot) {
        if (entry.Objective) executeClient('client.quest.selectQuest.Add', entry.ActorName, entry.MarkerReady);
    }
    storeQuests.set(snapshot);
};

window.questStore.selectQuest = (value) => selectQuest.set(typeof value==="string"?value:"");
