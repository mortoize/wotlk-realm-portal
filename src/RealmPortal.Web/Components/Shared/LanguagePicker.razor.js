export function install() {
    document.addEventListener('change', event => {
        const select = event.target;
        if (!(select instanceof HTMLSelectElement) || select.name !== 'language') return;
        const form = select.closest('form.language-picker');
        if (!form) return;
        form.elements.namedItem('returnUrl').value = location.pathname + location.search;
        form.requestSubmit();
    });
}
