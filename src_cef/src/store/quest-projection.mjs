// Presentation only. Server completion and reward rules remain authoritative.
const actorPattern = /^[a-zA-Z0-9_]{1,42}$/;
const returnStep = text => /^(?:\d+\.\s*)?верн(?:уться|ись)(?:\s|$)/i.test(String(text));

export function projectQuestSnapshot(value, getQuest) {
    if (!Array.isArray(value)) return [];
    const counts = new Map();
    for (const row of value) {
        if (typeof row?.ActorName === 'string') counts.set(row.ActorName, (counts.get(row.ActorName) || 0) + 1);
    }
    const result = [];
    for (const row of value) {
        if (typeof row?.ActorName !== 'string' || !actorPattern.test(row.ActorName) ||
            counts.get(row.ActorName) !== 1 || !Number.isInteger(row.Line) ||
            !Number.isInteger(row.Stage) || row.Stage < 0) continue;
        let info;
        try { info = getQuest(row.ActorName, row.Line); } catch (_) { continue; }
        if (!info?.Title || !Array.isArray(info.Tasks) || !info.Tasks.length ||
            row.Stage > info.Tasks.length) continue;
        const ready = row.Status === 1 && row.Complete === true;
        const last = info.Tasks.length - 1;
        const hasReturnStep = row.ActorName === 'npc_zdobich' && returnStep(info.Tasks[last]);
        const stage = ready && row.ActorName === 'npc_zdobich'
            ? (hasReturnStep ? last : info.Tasks.length)
            : row.Stage;
        const objective = ready && row.ActorName === 'npc_zdobich' && !hasReturnStep
            ? 'Вернуться к Дебичу'
            : info.Tasks[stage] || '';
        // For old snapshots retain the existing last-step marker convention.
        const markerReady = ready || (row.ActorName === 'npc_zdobich' && row.Line === 0) ||
            (typeof row.Complete !== 'boolean' && row.Stage === last);
        result.push({...info, ActorName:row.ActorName, Stage:stage, Objective:objective, MarkerReady:markerReady});
    }
    return result;
}
