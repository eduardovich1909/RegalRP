// Original commissioned thematic illustrations. These depict the category, not an exact prize.
// Select by server image ID, never by list position.
const covers=Object.freeze({
    keys_0:Object.freeze({caseId:0,theme:'daily',family:'daybreak',file:'keys_0.png'}),
    keys_1:Object.freeze({caseId:1,theme:'weapons',family:'tactical',file:'keys_1.png'}),
    keys_2:Object.freeze({caseId:2,theme:'free-vehicles',family:'garage',file:'keys_2.png'}),
    keys_3:Object.freeze({caseId:3,theme:'standard',family:'workshop',file:'keys_3.png'}),
    keys_4:Object.freeze({caseId:4,theme:'strange',family:'neon',file:'keys_4.png'}),
    keys_5:Object.freeze({caseId:5,theme:'special',family:'lounge',file:'keys_5.png'}),
    keys_6:Object.freeze({caseId:6,theme:'rare',family:'collector',file:'keys_6.png'}),
    keys_7:Object.freeze({caseId:7,theme:'intense',family:'speed',file:'keys_7.png'}),
    keys_8:Object.freeze({caseId:10,theme:'exotic',family:'exotic',file:'keys_8.png'}),
    keys_9:Object.freeze({caseId:8,theme:'menswear',family:'fashion',file:'keys_9.png'}),
    keys_10:Object.freeze({caseId:9,theme:'womenswear',family:'fashion',file:'keys_10.png'}),
    keys_11:Object.freeze({caseId:11,theme:'legendary',family:'atelier',file:'keys_11.png'}),
    keys_12:Object.freeze({caseId:12,theme:'interesting',family:'patrol',file:'keys_12.png'}),
    keys_13:Object.freeze({caseId:13,theme:'helicopter',family:'sky',file:'keys_13.png'}),
    keys_14:Object.freeze({caseId:14,theme:'armored',family:'armored',file:'keys_14.png'}),
    keys_15:Object.freeze({caseId:15,theme:'exclusive',family:'fireworks',file:'keys_15.png'}),
    keys_16:Object.freeze({caseId:16,theme:'snow-men',family:'snow',file:'keys_16.png'}),
    keys_17:Object.freeze({caseId:17,theme:'amethyst-men',family:'crystal',file:'keys_17.png'}),
    keys_18:Object.freeze({caseId:18,theme:'festive-men',family:'festive',file:'keys_18.png'}),
    keys_19:Object.freeze({caseId:19,theme:'snow-women',family:'snow',file:'keys_19.png'}),
    keys_20:Object.freeze({caseId:20,theme:'amethyst-women',family:'crystal',file:'keys_20.png'}),
    keys_21:Object.freeze({caseId:21,theme:'festive-women',family:'festive',file:'keys_21.png'})
});
export function caseCoverArt(image){
    return typeof image==='string'&&Object.prototype.hasOwnProperty.call(covers,image)?covers[image]:null;
}
