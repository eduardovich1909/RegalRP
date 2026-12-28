export const spawnData = Object.freeze({ none: -1, pos: 0, org: 1, house: 2 });
export function availableSpawnIds(houseId, fractionId, organizationId) {
    return [spawnData.pos, ...(houseId === "+" ? [spawnData.house] : []),
        ...((Number(fractionId) > 0 || Number(organizationId) > 0) ? [spawnData.org] : [])];
}
export function stepSpawnId(available, selected, direction) {
    if (!available.length) return spawnData.pos;
    const index = available.indexOf(selected);
    if (index < 0) return available[0];
    const delta = direction < 0 ? -1 : 1;
    return available[(index + delta + available.length) % available.length];
}
