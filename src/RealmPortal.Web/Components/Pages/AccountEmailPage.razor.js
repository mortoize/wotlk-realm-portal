export function readToken() {
    const token = new URLSearchParams(location.hash.slice(1)).get('token') || '';
    return /^[A-Fa-f0-9]{64}$/.test(token) ? token : '';
}
