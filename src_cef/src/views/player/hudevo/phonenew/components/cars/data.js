export const categorieName = {
    rent: "Аренда",
    property: "Личные",
    homeowner: "Домовладельца",
    homeprisoner: "Подселённого",
};

// Household rows remain accessible under All without masquerading as family or key grants.
export const categoryLabels = {
    personal: 'Личные', rent: 'Аренда', homeowner: 'Домовладельца', resident: 'Подселённого', family: 'Семейные', key: 'Доступ по ключу'
};
export const statusLabels = {
    road: 'На карте', stored: 'Припаркован', occupied: 'Транспорт занят', garage: 'В гараже', assigned: 'Место в гараже назначено',
    impound: 'На штрафстоянке', pending: 'Проверяется', 'air-service': 'Воздушная площадка', unavailable: 'Местоположение недоступно'
};
export const carKey = (car) => car?.category==='family' ? (Number.isSafeInteger(car.organizationId) && car.organizationId>0 && typeof car.number==='string' && car.number ? `family:${car.organizationId}:${car.number}` : '') : car?.isRent ? `rent:${car.number}:${car.date ?? ''}` : Number.isSafeInteger(car?.sqlId) && car.sqlId > 0 ? `car:${car.sqlId}` : '';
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

// Actual addon model metadata, not brand guessing or arbitrary string matching.
const verifiedRealLifeModels = new Set(['bmwm5']);
export const isRealLifeVehicle = model => typeof model==='string'&&verifiedRealLifeModels.has(model.trim().toLowerCase());
