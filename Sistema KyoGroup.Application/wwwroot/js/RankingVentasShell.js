(function () {
    'use strict';
    const tabs = Array.from(document.querySelectorAll('[data-rk-tab]'));
    const panels = Array.from(document.querySelectorAll('[data-rk-panel]'));
    if (!tabs.length || !panels.length) return;

    const valid = new Set(panels.map(p => p.dataset.rkPanel));

    function resolveSection() {
        const params = new URLSearchParams(location.search);
        const fromQuery = (params.get('sec') || '').toLowerCase();
        if (valid.has(fromQuery)) return fromQuery;
        const hash = (location.hash || '').replace(/^#/, '').toLowerCase();
        if (valid.has(hash)) return hash;
        return 'historial';
    }

    function show(name, push) {
        const sec = valid.has(name) ? name : 'historial';
        panels.forEach(p => {
            const on = p.dataset.rkPanel === sec;
            p.classList.toggle('is-active', on);
            p.hidden = !on;
        });
        tabs.forEach(t => {
            const on = t.dataset.rkTab === sec;
            t.classList.toggle('is-active', on);
            t.setAttribute('aria-selected', on ? 'true' : 'false');
        });
        const url = new URL(location.href);
        url.searchParams.set('sec', sec);
        url.hash = '';
        const next = url.pathname + '?' + url.searchParams.toString();
        if (push) history.pushState({ sec }, '', next);
        else history.replaceState({ sec }, '', next);
        window.dispatchEvent(new CustomEvent('rk:section', { detail: { name: sec } }));
        if (sec === 'historial' && window.gridRankingVentas) {
            try { window.gridRankingVentas.columns.adjust().draw(false); } catch { /* ignore */ }
        }
        if (sec === 'analisis') {
            setTimeout(() => window.dispatchEvent(new Event('resize')), 50);
        }
    }

    tabs.forEach(t => {
        t.addEventListener('click', e => {
            e.preventDefault();
            show(t.dataset.rkTab, true);
        });
    });

    document.addEventListener('click', e => {
        const goto = e.target.closest('[data-rk-goto]');
        if (!goto) return;
        e.preventDefault();
        show(goto.dataset.rkGoto, true);
    });

    window.addEventListener('popstate', () => show(resolveSection(), false));
    show(resolveSection(), false);
})();
