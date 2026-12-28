# Client event contract candidates

Entry graph: 203 JavaScript modules; 1050 literal call sites; 173 dynamic call sites; 473 declared server remote names. Static candidates are not all live defects. Comments are excluded by JS AST and C# token approximation.

Confirmed: old ATM route calls atmCB/atmVal; old atm fallback is not used by current ATM view. Current help sends gps.name, not old server.help.waypoint. Legacy fraction tablet fTable.OpenFraction is commented and old FractionsMenu route is absent; modern fraction/org menus are separate. Do not blindly create remote handlers. BusinessManage is different: /businessmanage is active and calls missing CEF view with only a draft in manage(not work); actions lack corresponding server handlers. Requires owner checks, real DB-backed history, transactional stock and pricing before enabling.

| Candidate remote event | Client call sites |
|---|---|
| Snake | shamancode/snake.js:29 (1 args) |
| VehicleTrailerAttach | player/hud.js:647 (2 args) |
| VehicleTrailerDeattach | player/hud.js:664 (1 args) |
| add_voice_listeners | player/voice.js:655 (1 args) |
| atm | player/atm.js:73 (3 args), player/atm.js:78 (3 args), player/atm.js:81 (2 args) |
| boomboxManageMenu | player/boombox.js:54 (0 args) |
| newchar | player/auth.js:204 (3 args) |
| remove_voice_listeners | player/voice.js:662 (1 args) |
| server.businessmanage.cancelOrder | business/businessmanage.js:94 (1 args) |
| server.businessmanage.changePrice | business/businessmanage.js:116 (1 args) |
| server.businessmanage.fillStocks | business/businessmanage.js:127 (1 args) |
| server.businessmanage.makeOrder | business/businessmanage.js:105 (1 args) |
| server.businessmanage.sellBiz | business/businessmanage.js:138 (0 args) |
| server.donate.roulette.load | player/donatemenu.js:228 (0 args) |
| server.help.waypoint | player/helpmenu.js:76 (1 args) |
| server.table.accessadd | fractions/menu.js:131 (2 args) |
| server.table.accessdelete | fractions/menu.js:127 (2 args) |
| server.table.call | fractions/menu.js:57 (2 args) |
| server.table.clothingSetRank | fractions/menu.js:101 (3 args) |
| server.table.createrank | fractions/menu.js:119 (1 args) |
| server.table.defaultrank | fractions/menu.js:166 (0 args) |
| server.table.defaultvrank | fractions/menu.js:171 (0 args) |
| server.table.dellorg | fractions/menu.js:144 (0 args) |
| server.table.dellrank | fractions/menu.js:151 (1 args) |
| server.table.dfracad | fractions/menu.js:77 (1 args) |
| server.table.editrank | fractions/menu.js:123 (2 args) |
| server.table.evacuation | fractions/menu.js:85 (1 args) |
| server.table.event | fractions/menu.js:136 (1 args) |
| server.table.fracad | fractions/menu.js:69 (1 args) |
| server.table.gethistory | fractions/menu.js:89 (2 args) |
| server.table.gps | fractions/menu.js:81 (1 args) |
| server.table.invite | fractions/menu.js:65 (1 args) |
| server.table.irank | fractions/menu.js:53 (2 args) |
| server.table.leave | fractions/menu.js:161 (0 args) |
| server.table.rank | fractions/menu.js:49 (2 args) |
| server.table.reprimand | fractions/menu.js:189 (3 args) |
| server.table.sellcar | fractions/menu.js:156 (1 args) |
| server.table.startEditClothingSet | fractions/menu.js:106 (3 args) |
| server.table.tuning | fractions/menu.js:180 (0 args) |
| server.table.ufracad | fractions/menu.js:73 (2 args) |
| server.table.uninvite | fractions/menu.js:61 (1 args) |
| server.table.upgrade | fractions/menu.js:175 (1 args) |
| server.table.vrank | fractions/menu.js:97 (2 args) |
| setFirstBoomboxURL | player/input.js:54 (1 args) |
| startRoll | casino/luckyWheel/events.js:19 (0 args) |
| updateBoomboxURL | player/input.js:56 (1 args) |
| wshop | player/weaponshop.js:20 (2 args) |
| wshopammo | player/weaponshop.js:23 (2 args) |
