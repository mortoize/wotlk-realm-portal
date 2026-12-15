export function start(url, interval = 300000) {
    let activeAt = Date.now(), refreshedAt = 0, pending = false, disposed = false;
    const touch = () => { activeAt = Date.now(); };
    const events = ['pointerdown', 'keydown', 'input', 'scroll'];
    for (const event of events) document.addEventListener(event, touch, {passive: true, capture: true});
    const timer = setInterval(async () => {
        if (disposed || pending || document.visibilityState !== 'visible' || activeAt <= refreshedAt || Date.now() - activeAt > interval) return;
        pending = true;
        try {
            const response = await fetch(url, {credentials: 'same-origin', cache: 'no-store', redirect: 'error'});
            if (response.status === 204) refreshedAt = activeAt;
        } catch { /* The next user action or request handles an unavailable/expired session. */ }
        finally { pending = false; }
    }, interval);
    return {dispose() {
        disposed = true; clearInterval(timer);
        for (const event of events) document.removeEventListener(event, touch, true);
    }};
}
