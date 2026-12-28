// Display the last confirmed server checkpoint, not a local XP timer.
export function passiveMinutesRemaining(milliseconds) {
    if (!Number.isInteger(milliseconds) || milliseconds < 0 || milliseconds >= 3600000)
        return null;
    return Math.ceil((3600000 - milliseconds) / 60000);
}
