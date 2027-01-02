// A wallpaper snapshot belongs to one open phone, never to the browser or account.
// The native transport is deliberately injected so its asynchronous lifetime can be tested.
export function createWallpaperSession(options, {read, write, publish, currentActor}) {
    let actor = Symbol('unset'), generation = 0, pending = null;
    let value = options[0], ready = false, active = true;

    function ensure() {
        if (!active || ready) return Promise.resolve(value);
        if (pending) return pending;
        const owner = actor, request = ++generation;
        const isCurrent = () => active && generation === request && actor === owner && currentActor() === owner;
        let result;
        try { result = read(); } catch (error) { result = Promise.reject(error); }
        pending = Promise.resolve(result).then(next => {
            if (isCurrent()) {
                pending = null;
                ready = true;
                value = options.includes(next) ? next : options[0];
                publish(value);
            }
            return value;
        }, () => {
            // Permit a later view to retry a real transport failure. A successful
            // empty/default preference, however, must not initiate duplicate reads.
            if (isCurrent()) pending = null;
            return value;
        });
        return pending;
    }

    function setActor(next) {
        if (!active) return Promise.resolve(value);
        if (actor !== next) {
            actor = next;
            ++generation;
            pending = null;
            ready = false;
            value = options[0];
            publish(value);
        }
        return ensure();
    }

    function commit(next, owner) {
        if (owner !== actor || owner !== currentActor() || !options.includes(next)) return false;
        if (ready && next === value) return false;
        // Existing settings save once on leaving the view (including closing the
        // phone). Preserve that write even when parent destruction runs first,
        // provided this draft still belongs to the active character.
        try { write(next); } catch { return false; }
        ++generation;
        pending = null;
        ready = true;
        value = next;
        if (active) publish(value);
        return true;
    }

    function close() {
        active = false;
        ++generation;
        pending = null;
    }

    return {setActor, ensure, commit, close};
}
