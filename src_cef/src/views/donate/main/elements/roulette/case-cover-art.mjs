// Original cover compositions using only the actual packaged reward/category
// renders. The key is the configured case image ID (not list order).
// Exact model renders absent from the package are never replaced with a
// different vehicle. The existing REGAL AUTO inventory voucher is used.
const item=id=>`inventoryItems/items/${id}.png`;
const vehicle=model=>`inventoryItems/vehicle/${model}.png`;
const store=name=>`store/${name}.png`;
const L=(path,x,y,w,h,rotation=0,opacity=1)=>{
    // Keep the silhouettes framed with breathing room rather than clipping
    // wheels, outfit hems or important object details at the cover edges.
    w=Math.min(96,w*.94);h=Math.min(94,h*.94);
    x=Math.max(w/2-6,Math.min(106-w/2,x));
    y=Math.max(h/2-4,Math.min(104-h/2,y));
    return {path,x,y,w,h,rotation,opacity};
};
const C=(caseId,theme,family,accent,tint,layers)=>Object.freeze({caseId,theme,family,accent,tint,layers:Object.freeze(layers.map(Object.freeze))});
const auto=item(220),rb=store('big-redbucks'),cash=store('money');
// Clothing renders are the genuine inventory *category* props. They do not
// claim to depict an unavailable exact drawable/texture of an awarded garment.
const covers=Object.freeze({
    keys_0:C(0,'daily','daybreak','#78c8cc','#244e53',[
        L(item(230),77,43,58,112,-14,.86),L(item(223),29,64,42,82,-13),L(item(226),42,48,43,107,-17),L(item(1),63,69,52,92,6)
    ]),
    keys_1:C(1,'weapons','tactical','#bdc18c','#3d4b31',[
        L(item(-9),65,49,65,119,7),L(item(180),35,57,43,103,-21),L(item(189),47,75,33,62,-12),L(item(1),80,72,34,60,8)
    ]),
    keys_2:C(2,'free-vehicles','garage','#8ed3fa','#1c465e',[
        L(vehicle('scorcher'),69,38,53,91,-8,.94),L(vehicle('bmx'),24,48,49,83,-7,.95),L(vehicle('bagger'),57,69,86,114,0)
    ]),
    keys_3:C(3,'standard','workshop','#ecc67b','#544126',[
        L(item(234),79,46,43,123,23),L(item(244),21,49,40,113,-23),L(item(233),52,47,48,119,-9),L(item(1),66,75,43,69,6)
    ]),
    keys_4:C(4,'strange','neon','#96d5a5','#274b3d',[
        L(item(228),76,34,45,78,10),L(item(236),24,47,40,114,-24),L(vehicle('bati2'),58,67,87,118,0)
    ]),
    keys_5:C(5,'special','lounge','#e8ad83','#593827',[
        L(item(185),75,43,43,108,22),L(auto,25,58,44,76,-13),L(item(249),55,62,53,122,0)
    ]),
    keys_6:C(6,'rare','collector','#baa8ff','#42356b',[
        L(item(193),77,43,38,119,24),L(auto,30,49,49,94,-9),L(item(189),63,66,55,110,-10)
    ]),
    keys_7:C(7,'intense','speed','#f18d8b','#642c34',[
        L(rb,77,58,39,88,12,.72),L(auto,48,42,69,100,-11),L(auto,51,60,70,104,7)
    ]),
    // Case10 is image keys_8; do not use array position to select art.
    keys_8:C(10,'exotic','exotic','#f5bc64','#5f4823',[
        L(vehicle('patriot2'),67,38,72,72,-3,.80),L(vehicle('tyrant'),31,52,72,93,-6),L(vehicle('nero2'),62,72,89,111,1)
    ]),
    keys_9:C(8,'menswear','fashion','#91baff','#344866',[
        L(item(-4),31,55,46,110,-9),L(item(-11),59,42,57,112,6),L(item(-6),69,78,40,54,-8),L(item(-14),89,49,22,69,10)
    ]),
    keys_10:C(9,'womenswear','fashion','#e6a5ca','#623a55',[
        L(item(-7),22,35,37,84,-12),L(item(-11),55,42,57,112,-5),L(item(-4),77,55,44,103,9),L(item(-5),34,72,37,69,-13)
    ]),
    keys_11:C(11,'legendary','atelier','#eccd85','#59491e',[
        L(rb,28,61,36,75,-9,.72),L(item(-11),58,46,71,122,3)
    ]),
    keys_12:C(12,'interesting','patrol','#9db6ed','#384b73',[
        L(rb,77,64,40,85,12,.72),L(auto,46,48,72,104,-8),L(auto,55,67,61,86,10,.94)
    ]),
    keys_13:C(13,'helicopter','sky','#91d9ef','#2d526e',[
        L(vehicle('maverick'),72,34,63,87,-10,.82),L(vehicle('swift'),34,57,74,98,-6,.94),L(vehicle('volatus'),60,70,91,117,0)
    ]),
    keys_14:C(14,'armored','armored','#bdc3cb','#414851',[
        L(cash,77,65,38,83,12,.72),L(auto,40,42,64,94,-10),L(auto,58,62,68,103,6)
    ]),
    keys_15:C(15,'exclusive','fireworks','#e8a17d','#563b4a',[
        L(item(216),21,53,38,101,-12),L(item(217),44,69,41,84,4),L(item(218),68,43,51,107,9),L(item(219),80,71,40,86,6)
    ]),
    keys_16:C(16,'snow-men','snow','#a5deff','#315974',[
        L(item(-4),32,61,55,108,-11),L(item(-11),62,44,69,124,7)
    ]),
    keys_17:C(17,'amethyst-men','crystal','#c6a0ff','#583675',[
        L(item(-11),38,42,64,114,-10),L(item(-4),68,61,56,110,12)
    ]),
    keys_18:C(18,'festive-men','festive','#e8bd73','#5c3529',[
        L(item(-4),66,63,51,105,10),L(item(-11),36,41,68,120,-9)
    ]),
    keys_19:C(19,'snow-women','snow','#d5f2ff','#3c6678',[
        L(item(-11),37,38,63,117,-15),L(item(-4),68,62,53,110,9)
    ]),
    keys_20:C(20,'amethyst-women','crystal','#eda5df','#693c72',[
        L(item(-4),26,58,51,112,-13),L(item(-11),64,44,70,119,11)
    ]),
    keys_21:C(21,'festive-women','festive','#e5a6b4','#693943',[
        L(item(-11),38,50,67,112,-13,.88),L(item(-11),65,49,66,116,12)
    ])
});
export function caseCoverArt(image){
    return typeof image==='string'&&Object.prototype.hasOwnProperty.call(covers,image)?covers[image]:null;
}
