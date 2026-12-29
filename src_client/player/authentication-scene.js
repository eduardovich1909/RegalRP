// A small, closed camera path over the actual GTA world. No CEF media assets.
// Uses the existing authentication position (already known to stream correctly).
const origin = Object.freeze({ x: 723.5045, y: 851.446, z: 382.3506 });
const target = Object.freeze({ x: 225, y: -755, z: 135 });
const duration = 36000;
const fov = 58;
function pose(elapsed) {
    const phase = Math.max(0, elapsed) / duration * Math.PI * 2;
    return {
        x: origin.x + 23 * Math.sin(phase),
        y: origin.y + 14 * (1 - Math.cos(phase)),
        z: origin.z + 3.5 * (1 - Math.cos(phase))
    };
}
function createSceneController({isActive, setNight, now = Date.now}) {
    let current = null, startedAt = 0;
    function stop() {
        if (!current) return;
        current = null;
        setNight(false);
    }
    function tick() {
        if (!current) return;
        if (!isActive(current)) { stop(); return; }
        const p = pose(now() - startedAt);
        current.setCoord(p.x, p.y, p.z);
        current.pointAtCoord(target.x, target.y, target.z);
    }
    function start(camera) {
        stop();
        if (!camera || !isActive(camera)) return;
        current = camera;
        startedAt = now();
        try { setNight(true); tick(); }
        catch (error) { stop(); throw error; }
    }
    return {start, tick, stop};
}
module.exports = {origin, fov, createSceneController};
