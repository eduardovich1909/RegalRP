// One local presentation of the independent existing native invincibility owners.
function localInvincible({admingm=false,deathTimer=false,death=false,flying=false,zone=false,admin=false}={}) {
    return Boolean(admingm || deathTimer || death || flying || (zone && !admin));
}
module.exports = {localInvincible};
