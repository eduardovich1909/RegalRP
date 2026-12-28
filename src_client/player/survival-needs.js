// Display only. The server owns elapsed time, HP, and consumed items.
module.exports = (gm, mp) => {
    gm.events.add("client.survival.needs", (hunger, thirst) => {
        if (!Number.isInteger(hunger) || hunger < 0 || hunger > 100 ||
            !Number.isInteger(thirst) || thirst < 0 || thirst > 100) return;
        mp.gui.emmit(`window.charStore.survivalNeeds(${hunger},${thirst})`);
    });
};
