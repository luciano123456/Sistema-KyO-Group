(function () {
    'use strict';
    // Aviso que deja la pantalla de detalle de una venta antes de volver a la lista (ver VentasDetalle.js).
    try {
        const aviso = sessionStorage.getItem('kyo.ventas.aviso');
        if (aviso) {
            sessionStorage.removeItem('kyo.ventas.aviso');
            window.addEventListener('load', () => window.KyoToast?.show('success', aviso));
        }
    } catch { /* sin sessionStorage: se omite el aviso */ }
    const tabs = Array.from(document.querySelectorAll('[data-vx-tab]'));
    const panels = Array.from(document.querySelectorAll('[data-ventas-panel]'));
    if (!tabs.length || !panels.length) return;

    const valid = new Set(panels.map(p => p.dataset.ventasPanel));

    function resolveSection() {
        const params = new URLSearchParams(location.search);
        const fromQuery = (params.get('sec') || '').toLowerCase();
        if (valid.has(fromQuery)) return fromQuery;
        const hash = (location.hash || '').replace(/^#/, '').toLowerCase();
        if (valid.has(hash)) return hash;
        return 'dashboard';
    }

    function show(name, push) {
        const sec = valid.has(name) ? name : 'dashboard';
        panels.forEach(p => {
            const on = p.dataset.ventasPanel === sec;
            p.classList.toggle('is-active', on);
            p.hidden = !on;
        });
        tabs.forEach(t => {
            const on = t.dataset.vxTab === sec;
            t.classList.toggle('is-active', on);
            t.setAttribute('aria-selected', on ? 'true' : 'false');
        });
        const url = new URL(location.href);
        url.searchParams.set('sec', sec);
        url.hash = '';
        if (push) history.pushState({ sec }, '', url.pathname + '?' + url.searchParams.toString());
        else history.replaceState({ sec }, '', url.pathname + '?' + url.searchParams.toString());
        window.dispatchEvent(new CustomEvent('vx:section', { detail: { name: sec } }));
        if (sec === 'analisis') {
            setTimeout(() => window.dispatchEvent(new Event('resize')), 50);
        }
    }

    tabs.forEach(t => {
        t.addEventListener('click', e => {
            e.preventDefault();
            show(t.dataset.vxTab, true);
        });
    });

    document.addEventListener('click', e => {
        const goto = e.target.closest('[data-vx-goto]');
        if (!goto) return;
        e.preventDefault();
        show(goto.dataset.vxGoto, true);
    });

    window.addEventListener('popstate', () => show(resolveSection(), false));
    show(resolveSection(), false);
})();
