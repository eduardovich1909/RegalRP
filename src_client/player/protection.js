const {localInvincible} = require('./protection-policy.cjs');
global.safeZoneProtection = false;
global.refreshLocalInvincibility = () => {
    if (!global.localplayer) return;
    global.localplayer.setInvincible(localInvincible({
        admingm: global.admingm,
        deathTimer: global.deathTimerOn,
        death: global.isDeath,
        flying: global.fly && global.fly.flying,
        zone: global.safeZoneProtection,
        admin: global.isAdmin,
    }));
};
