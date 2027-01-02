// Native RAGE storage only; never expose tokens through CEF or diagnostics.
const KEY = 'regalRpRemember';
const valid = (value: unknown): value is string => typeof value === 'string' && /^[A-Za-z0-9_-]{43}$/.test(value);

export interface RememberStorage {
    data: Record<string, unknown>;
    flush(): void;
}
type ResumeSender = (event: 'server.session.resume', token: string) => void;

export function store(storage: RememberStorage | null | undefined, token: unknown): boolean {
    if (!storage) return false;
    try {
        if (valid(token)) storage.data[KEY] = token;
        else delete storage.data[KEY];
        storage.flush();
        return true;
    } catch (_) { return false; }
}

export function resume(storage: RememberStorage | null | undefined, login: unknown, send: ResumeSender): boolean {
    if (!storage || typeof login !== 'string' || !login || login === '-1' || login === '-99') return false;
    try {
        const token = storage.data[KEY];
        if (!valid(token)) {
            if (token !== undefined) store(storage, null);
            return false;
        }
        send('server.session.resume', token);
        return true;
    } catch (_) { return false; }
}
