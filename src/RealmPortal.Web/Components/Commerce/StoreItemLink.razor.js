export function show(anchor, tooltip, owner) {
    // Escape/navigation may remove a tooltip while this module is still importing.
    if (!anchor?.isConnected || !tooltip?.isConnected) return { position() {}, dispose() {} };
    const position = () => {
        if (!tooltip.isConnected) return;
        const rect = anchor.getBoundingClientRect();
        tooltip.style.left = `${Math.max(12, Math.min(rect.left, innerWidth - tooltip.offsetWidth - 12))}px`;
        const below = rect.bottom + 6;
        tooltip.style.top = `${Math.max(12, below + tooltip.offsetHeight < innerHeight - 12 ? below : rect.top - tooltip.offsetHeight - 6)}px`;
    };
    const observer = new ResizeObserver(position); observer.observe(tooltip);
    const escape = event => {
        if (event.key === 'Escape') { tooltip.hidden = true; owner.invokeMethodAsync('Dismiss').catch(() => {}); }
    };
    addEventListener('keydown', escape); addEventListener('resize', position); addEventListener('scroll', position, true);
    position();
    return { position, dispose() {
        observer.disconnect(); removeEventListener('keydown', escape); removeEventListener('resize', position); removeEventListener('scroll', position, true);
    }};
}
