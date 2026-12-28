// Display-only mirror of server ProgressionRules; never used to award XP.
export function experienceThreshold(level) {
    const valid = Number.isInteger(level) && level >= 0 && level <= 2147483647;
    return ((valid ? level : 0) + 1) * 4;
}

function safeExperience(exp) {
    return Number.isFinite(exp) && exp > 0 ? exp : 0;
}

export function experiencePercent(level, exp) {
    return Math.min(100, safeExperience(exp) * 100 / experienceThreshold(level));
}

export function experienceRemaining(level, exp) {
    return Math.max(0, experienceThreshold(level) - safeExperience(exp));
}
