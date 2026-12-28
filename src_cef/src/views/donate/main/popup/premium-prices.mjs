// These tiers mirror the authoritative server prices in Donate.cs.
// A nonstandard alphanumeric plate uses the existing tier 5 price.
const platePrices = [
    [500000, "$", "Обычный"],
    [5000, "RB", "Редкий"],
    [7000, "RB", "Уникальный"],
    [10000, "RB", "Уникальный"],
    [15000, "RB", "Люкс"],
    [15000, "RB", "Люкс"]
];
const simPrices = [
    [55000, "RB", "Люкс"], [45000, "RB", "Люкс"], [35000, "RB", "Люкс"],
    [25000, "RB", "Редкий"], [20000, "RB", "Редкий"], [15000, "RB", "Уникальный"],
    [10000, "RB", "Уникальный"], [7500, "RB", "Уникальный"], [5000, "RB", "Обычный"]
];
export function platePrice(value) {
    const text=String(value??"").toUpperCase();
    let tier=5;
    if(/^[A-Z][0-9]{3}[A-Z]$/.test(text)) {
        let same=0;
        for(let i=1;i<4;i++)for(let j=i+1;j<4;j++)if(text[i]===text[j])same++;
        tier=(text[0]===text[4]?1:0)+(same===0?0:same===3?3:text[1]===text[3]?2:1);
    }
    return platePrices[tier];
}
export function simPrice(value) {
    const number=Number(value);
    if(!Number.isInteger(number)||number<1||number>999999999)return [0,"RB","Обычный"];
    return simPrices[String(number).length-1];
}
