// Server owns the clock and XP; this module only forwards validated snapshots
// to the established level HUD. Salary PayDay does not trigger an XP animation.
module.exports = (gm, mp, state) => {
    gm.events.add("client.progression.active", active => {
        if (typeof active === "boolean") mp.gui.emmit(`window.charStore.passiveXpActive(${active})`);
    });
    gm.events.add("payday.salary", cash => {
        if (Number.isFinite(cash) && cash > 0 && !state.menuCheck())
            mp.gui.emmit(`window.PayDay(${cash})`);
    });
    gm.events.add("client.progression.passive", (exp, level, remainder, earned) => {
        if (!Number.isInteger(exp) || exp < 0 || !Number.isInteger(level) || level < 0 ||
            !Number.isInteger(remainder) || remainder < 0 || remainder >= 3600000) return;
        mp.events.call("client.charStore.EXP", exp);
        mp.events.call("client.charStore.LVL", level);
        mp.gui.emmit(`window.charStore.passiveXpMilliseconds(${remainder})`);
        if (earned === true) mp.gui.emmit("window.updateLevel()");
    });
};
