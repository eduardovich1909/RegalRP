export const categorieName = {
    rent: "Аренда",
    property: "Личные",
    homeowner: "Домовладельца",
    homeprisoner: "Подселённого",
};

// Only categories emitted by the current REGAL server. Do not invent key,
// organization or commercial ownership categories without a real data source.
export const categoryLabels = {
    personal: 'Личные', rent: 'Аренда', homeowner: 'Домовладельца', resident: 'Подселённого'
};
export const statusLabels = {
    road: 'На карте', stored: 'Припаркован', occupied: 'Транспорт занят', garage: 'В гараже', assigned: 'Место в гараже назначено',
    impound: 'На штрафстоянке', pending: 'Проверяется', 'air-service': 'Воздушная площадка', unavailable: 'Местоположение недоступно'
};
export const carKey = (car) => car?.isRent ? `rent:${car.number}:${car.date ?? ''}` : Number.isSafeInteger(car?.sqlId) && car.sqlId > 0 ? `car:${car.sqlId}` : '';
export const statusLabel = car => statusLabels[car?.status] || statusLabels.unavailable;
const favoriteStorage = scope => Number.isSafeInteger(scope) && scope > 0 ? `regal:auto-plus:favorites:${scope}` : null;
export function loadFavorites(scope) {
    try {
        const key = favoriteStorage(scope);
        if (!key) return [];
        const saved = JSON.parse(localStorage.getItem(key) || '[]');
        return Array.isArray(saved) ? saved.filter(x => typeof x === 'string').slice(0,200) : [];
    } catch { return []; }
}
export function saveFavorites(scope, values) {
    try {const key=favoriteStorage(scope); if(key) localStorage.setItem(key,JSON.stringify(values.slice(0,200)));} catch { /* local preference only */ }
}
