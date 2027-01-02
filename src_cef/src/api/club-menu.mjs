import contract from '../../../shared/club-menu.cjs';
export const {normalize,allowed,artPath}=contract;
// Verified against actual CEF itemsInfo.js and server Chars.Repository
// ItemsInfo. Two flavored Russian entries are only described as alcoholic
// drinks, so do not invent a specific spirit or alcohol percentage.
const TYPES=Object.freeze({20:'Алкогольный напиток',21:'Алкогольный напиток',22:'Водка',23:'Пиво',24:'Ликёр',25:'Виски',26:'Игристое вино',27:'Ликёр',28:'Горький ликёр',29:'Коньяк',30:'Коньяк',31:'Винный напиток'});
export const typeFor=itemId=>Object.prototype.hasOwnProperty.call(TYPES,itemId)?TYPES[itemId]:'Алкогольный напиток';
