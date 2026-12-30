// Client-side feedback mirrors the native and server validation. It cannot grant access.
export function registrationIssues(login,email,password,repeat) {
    return {
        login: typeof login !== 'string' || !/^[a-zA-Z0-9_]{3,32}$/.test(login),
        email: typeof email !== 'string' || email.length > 100 || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email),
        password: typeof password !== 'string' || password.length < 10 || password.length > 128,
        repeat: typeof repeat !== 'string' || password !== repeat
    };
}
