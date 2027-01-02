import { onDestroy } from 'svelte';
import rpc from 'rage-rpc';

// A group belongs to an actual mounted view, not just its name. Outgoing
// transitions and nested legacy groups may finish after a replacement mounts.
const groups = [];
const currentGroup = () => groups[groups.length - 1];

export let setGroup = (_groupName) => {
    const group = { name: _groupName, alive: true };
    groups.push(group);
    onDestroy(() => {
        group.alive = false;
        // Existing child teardown hooks save pending rank/access edits during
        // destruction. Retain the old route until those synchronous hooks run,
        // but remove only this registration, never a succeeding view.
        setTimeout(() => {
            const index = groups.indexOf(group);
            if (index !== -1) groups.splice(index, 1);
        }, 0);
    });
}

export let executeClientToGroup = (eventName, ...args) => {
    const group = currentGroup();
    if (group && window.mp !== undefined)
        window.mp.trigger("client" + group.name + eventName, ...args);
}

export let executeClientAsyncToGroup = async (eventName, ...args) => {
    const group = currentGroup();
    const isCurrent = () => group.alive && currentGroup()?.name === group.name;
    if (!group?.alive || window.mp === undefined) return null;
    try {
        const result = await rpc.callClient("rpc" + group.name + eventName, ...args);
        return isCurrent() ? result : null;
    } catch (error) {
        if (isCurrent()) throw error;
        return null;
    }
}

/////

export let executeClient = (eventName, ...args) => {
    //console.log(`[debug] Execute client ${eventName}: ${args}`);
    if(window.mp !== undefined)
        window.mp.trigger(eventName, ...args);
}

export let invokeMethod = (invokeName, ...args) => {
    //console.log(`[debug] Invoke method ${invokeName}: ${args}`);
    if(window.mp !== undefined) window.mp.invoke(invokeName, ...args);
}

export let executeClientAsync = async (eventName, ...args) => {
    if(window.mp !== undefined)
        return await rpc.callClient ("rpc." + eventName, ...args);

    return null;
}