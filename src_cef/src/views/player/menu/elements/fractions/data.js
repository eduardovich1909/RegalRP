import { writable } from 'svelte/store';

const tableType = {
    fraction: 0,
    organization: 1
}

let selectedType = tableType.fraction;
let rankRequest = 0;

export const setTableType = (typeName) => {
    rankRequest++;
    selectedType = typeName === "Fractions" ? tableType.fraction : tableType.organization;
}

export const isFraction = () => selectedType === tableType.fraction;
export const isOrganization = () => selectedType === tableType.organization;


export const selectPopup = writable(null);

let popupData = null;

export const setPopup = (name = null, data = null) => {
    if (name) rankRequest++;
    popupData = data;
    selectPopup.set(name);

    if (!name)
        onInputBlur();
    else
        onInputFocus();
}
export const getPopupData = () => popupData;
//


export const selectTableView = writable(null);

export const setView = (name = null) => {
    rankRequest++;
    selectTableView.set(name);
}

import { executeClientToGroup, executeClientAsyncToGroup } from "api/rage";

export const getLog = (uuid = -1, isStock = false, text = "", pageId = -1) => {
    executeClientToGroup("getLog", uuid, isStock, text, pageId)
}

export const accessType = {
    Add:  0,
    Remove: 1,
    Skip: 2
}

export const onUpdateRank = (title, icon, text, remoteName, id, callback = null) => {
    const request = ++rankRequest;
    executeClientAsyncToGroup("getRanks").then((result) => {
        if (request !== rankRequest || typeof result !== "string") return;
        let rows;
        try { rows = JSON.parse(result); } catch { return; }
        if (!Array.isArray(rows) || !rows.length) return;
        const ranks = rows.filter(item => item && item.id != null && typeof item.name === "string")
            .map(item => ({id:item.id, name:`${item.id}. ${item.name}`}));
        if (!ranks.length) return;
        // Pin both the target and the popup instance; never let a later read or
        // a superseding selector redirect an existing confirmation.
        const shown = rankRequest + 1;
        const data = {
            headerTitle:title, headerIcon:icon, listTitle:text, list:ranks, button:'Выбрать',
            callback: rank => {
                if (rankRequest !== shown || popupData !== data || !ranks.some(item => item.id === rank)) return;
                if (callback) callback(rank);
                else executeClientToGroup(remoteName, id, rank);
            }
        };
        setPopup("List", data);
    });
}

export const onInputFocus = () => {
    executeClientToGroup ('inputFocus', true);
}

export const onInputBlur = () => {
    executeClientToGroup ('inputFocus', false);
}