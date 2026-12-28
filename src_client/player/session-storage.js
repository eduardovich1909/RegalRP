// Native RAGE storage only; never expose tokens through CEF or diagnostics.
const KEY = 'regalRpRemember';
const valid = value => typeof value === 'string' && /^[A-Za-z0-9_-]{43}$/.test(value);

function store(storage, token) {
    try {
        if (valid(token)) storage.data[KEY] = token;
        else delete storage.data[KEY];
        storage.flush();
        return true;
    } catch (_) { return false; }
}

function resume(storage, login, send) {
    if (typeof login !== 'string' || !login || login === '-1' || login === '-99') return false;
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
module.exports = { store, resume };
