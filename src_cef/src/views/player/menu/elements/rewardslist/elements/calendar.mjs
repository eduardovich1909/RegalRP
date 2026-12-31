export const WEEKLY_SLOT=7;
const validStatus = status => Number.isInteger(status)&&status>=0&&status<=4;
const nonnegativeInt = value => Number.isSafeInteger(value)&&value>=0?value:null;
const validDate = value => {
    if(typeof value!=='string'||!/^\d{4}-\d{2}-\d{2}$/.test(value))return null;
    const date=new Date(value+'T00:00:00Z');
    return Number.isNaN(date.getTime())||date.toISOString().slice(0,10)!==value?null:value;
};
export function normalizeCalendar(value) {
    if(!Array.isArray(value))return [];
    const rows=new Map();
    for(const entry of value){
        if(!entry||!Number.isInteger(entry.day)||entry.day<0||entry.day>WEEKLY_SLOT||rows.has(entry.day))continue;
        const status=validStatus(entry.status)?entry.status:0;
        // Never keep unclaimed item metadata in component state, including stale legacy packets.
        const row={day:entry.day,status,date:validDate(entry.date),time:nonnegativeInt(entry.time),required:nonnegativeInt(entry.required)};
        if(status===1){
            row.desc=typeof entry.desc==='string'?entry.desc:'';
            row.type=entry.type;
            row.itemId=entry.itemId;
            row.data=entry.data;
            row.image=entry.image;
        }
        rows.set(row.day,row);
    }
    return [...rows.values()].sort((a,b)=>a.day-b.day);
}
export function formatDay(date) {
    const value=validDate(date);
    return value?String(Number(value.slice(8,10))):'—';
}
export function formatCalendarRange(rows) {
    const start=validDate(rows.find(row=>row.day===0)?.date);
    const end=validDate(rows.find(row=>row.day===6)?.date);
    if(!start||!end)return 'Текущая неделя';
    const formatter=new Intl.DateTimeFormat('ru-RU',{day:'numeric',month:'long',timeZone:'UTC'});
    return formatter.format(new Date(start+'T00:00:00Z'))+' — '+formatter.format(new Date(end+'T00:00:00Z'));
}
export function weeklyProgress(row) {
    const required=nonnegativeInt(row?.required);
    if(!required)return null;
    const remaining=row.status===1||row.status===2?0:nonnegativeInt(row.time);
    if(remaining===null)return null;
    return {required,done:Math.max(0,required-remaining),percent:100*Math.max(0,required-remaining)/required};
}
export function formatMinutes(value) {
    return Number.isSafeInteger(value)&&value>=0?String(Math.floor(value/60)).padStart(2,'0')+':'+String(value%60).padStart(2,'0')+':00':'—';
}
