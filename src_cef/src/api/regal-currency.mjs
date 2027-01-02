// Display aliases only. Existing wire keys, DB fields and quote discriminators stay unchanged.
export const REGAL_CURRENCY_NAME='Regal Coins';
export const REGAL_CURRENCY_SYMBOL='RC';
export const currencyDisplaySymbol=wire=>wire==='RB'?REGAL_CURRENCY_SYMBOL:wire;
// Only call for trusted server-defined currency rewards/descriptions; no user chat or IDs.
export const currencyRewardText=text=>typeof text==='string'?text.replace(/\bRed[Bb]ucks\b/g,REGAL_CURRENCY_NAME).replace(/\bRB\b/g,REGAL_CURRENCY_SYMBOL):text;
export const isCurrencyCaseReward=reward=>typeof reward?.title==='string'&&reward.title.split(' | ',1)[0].trim()==='RedBucks';
