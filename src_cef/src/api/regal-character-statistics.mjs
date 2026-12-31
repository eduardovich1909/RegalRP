// Treat absent/unverified data as unavailable, never as a zero balance/history.
const finiteInteger = value => {
    if (typeof value !== 'number' && typeof value !== 'string') return null;
    if (typeof value === 'string' && !/^-?\d+$/.test(value.trim())) return null;
    const n = Number(value);
    return Number.isSafeInteger(n) ? n : null;
};
export function combinedBalance(cash, bank) {
    const a=finiteInteger(cash), b=finiteInteger(bank);
    if(a===null||b===null||!Number.isSafeInteger(a+b))return null;
    return a+b;
}
export const periods = Object.freeze([
    ['today','День'],['week','Неделя'],['month','Месяц'],['year','Год'],['all','Всё время']
].map(Object.freeze));
// WeekTime is the existing server weekly counter, appended to the stats wire.
// Older snapshots lacking it remain unavailable; never extrapolate from other counters.
export function onlineMinutes(data, period) {
    const fields={today:'TodayTime',week:'WeekTime',month:'MonthTime',year:'YearTime',all:'TotalTime'};
    const field=Object.prototype.hasOwnProperty.call(fields,period)?fields[period]:null;
    const value=field?finiteInteger(data?.[field]):null;
    return value!==null&&value>=0?value:null;
}
export function financialPeriod(_data,_period,_direction) {
    // No authoritative complete, deduplicated income/expense ledger is projected yet.
    return null;
}
