// Public shape of the existing runtime-validated weather-forecast.cjs.
// Both RAGE and CEF use that same validator; no second parser or server protocol.
export interface WeatherCurrent {
    weatherId: number;
    hour: number;
    minute: number | null;
    temp: number | null;
}
export interface WeatherKnown extends WeatherCurrent {
    minute: number;
    temp: number;
}
export interface WeatherSlot extends WeatherKnown {
    start: number;
}
export interface WeatherDay {
    date: string;
    weekday: number;
    weatherId: number;
    min: number;
    max: number;
    complete: boolean;
    samples: number;
}
export interface WeatherSnapshot {
    version: 1;
    revision: number;
    serverUnix: number;
    today: string;
    overrideActive: boolean;
    current: WeatherCurrent;
    slots: WeatherSlot[];
    days: WeatherDay[];
}
export function parse(raw: unknown): unknown;
export function current(row: unknown): WeatherCurrent | null;
export function snapshot(input: unknown): WeatherSnapshot | null;
export function legacy(input: unknown): WeatherKnown[] | null;
export function degrees(value: unknown): string;
export function rangePosition(day: unknown, min: unknown, max: unknown): {left: number; width: number} | null;
