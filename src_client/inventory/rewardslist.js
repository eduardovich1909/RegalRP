gm.events.add('client.rewardslist.day.load', () => {
    mp.events.callRemote("server.rl.day.load");
});

gm.events.add('client.rewardslist.day.init', (json) => {
    try {
        const rows = JSON.parse(json);
        if (!Array.isArray(rows)) return;
        const awards = rows.filter(item => Array.isArray(item) && Number.isInteger(item[0]) && item[0]>=0 && item[0]<=7)
            .map(item => {
                const received=item[6]===1;
                return {
                    day:item[0], status:item[6] ?? 0, time:item[7], date:item[8], required:item[9],
                    desc:received ? item[1] : null, type:received ? item[2] : null,
                    itemId:received ? item[3] : null, data:received ? item[4] : null,
                    image:received ? item[5] : null
                };
            });
        mp.gui.emmit(`window.listernEvent('rewardList.day.init', ${JSON.stringify(JSON.stringify(awards))});`);
    } catch { /* malformed server projection is ignored */ }
});

gm.events.add('client.rewardslist.day.take', (slotId) => {
    if (!global.antiFlood("rl_day", 250))
        return true;

    mp.events.callRemote("server.rl.day.take", slotId);
});

//Донат

gm.events.add('client.rewardslist.donate.load', () => {
    mp.events.callRemote("server.rl.donate.load");
});

gm.events.add('client.rewardslist.donate.init', (json) => {

    json = JSON.parse(json);

    let awards = [];

    json.forEach((item) => {
        awards.push({
            index: item[0],
            //title: item[1],
            desc: item[1],
            type: item[2],
            itemId: item[3],
            data: item[4],
            image: item[5],
            status: item[6],
            donate: item[7],
            maxDonate: item[8],
        })
    })

    mp.gui.emmit(`window.listernEvent ('rewardList.donate.init', '${JSON.stringify(awards)}');`);
});

gm.events.add('client.rewardslist.donate.take', (slotId) => {
    if (!global.antiFlood("rl_donate", 250))
        return true;

    mp.events.callRemote("server.rl.donate.take", slotId);
});