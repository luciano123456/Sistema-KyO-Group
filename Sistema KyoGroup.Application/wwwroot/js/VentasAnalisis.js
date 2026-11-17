(function () {
    'use strict';
    const C = window.VentasCore;
    const form = document.getElementById('vxAnalysisFilters');
    if (!C || !form) return;
    const local = document.getElementById('vxAnLocal');
    const desde = document.getElementById('vxAnDesde');
    const hasta = document.getElementById('vxAnHasta');
    const state = document.getElementById('vxAnalysisState');
    const charts = {};
    // Azul / celeste / verde / ambar (sin violetas ni rosas).
    const palette = ['#2f7dff', '#26c6da', '#43a047', '#f59e0b', '#7aa7d9', '#ef6c00', '#8bc34a', '#90a4ae'];
    const FONT = { family: 'system-ui, -apple-system, "Segoe UI", sans-serif', size: 11 };
    let booted = false;
    let last = null; // últimos datos, para redibujar si cambia el tema

    const set = (id, value) => {
        const el = document.getElementById(id);
        if (el) el.textContent = value;
    };
    const filters = () => ({
        idLocal: C.localId(local),
        desde: desde?.value || '',
        hasta: hasta?.value || ''
    });
    const isDark = () => document.documentElement.getAttribute('data-theme') === 'dark';
    const theme = () => isDark()
        ? { tick: '#b7cbe6', grid: 'rgba(110,186,255,0.14)', line: '#3b8cff', fill: 'rgba(59,140,255,0.16)', second: '#5fd48a', paper: '#101c30', tipBg: '#0b1426', tipText: '#e7f2ff' }
        : { tick: '#475569', grid: 'rgba(15,23,42,0.08)', line: '#1565c0', fill: 'rgba(21,101,192,0.10)', second: '#2e9a4e', paper: '#ffffff', tipBg: '#0f172a', tipText: '#ffffff' };

    /** $ 1,2 M / $ 850 mil: legible en el eje sin ocupar mucho lugar. */
    function shortMoney(v) {
        const n = Number(v) || 0, a = Math.abs(n);
        const f = x => x.toLocaleString('es-AR', { maximumFractionDigits: 1 });
        if (a >= 1e9) return '$ ' + f(n / 1e9) + ' mil M';
        if (a >= 1e6) return '$ ' + f(n / 1e6) + ' M';
        if (a >= 1e3) return '$ ' + f(n / 1e3) + ' mil';
        return '$ ' + f(n);
    }

    function destroy(id) {
        charts[id]?.destroy();
        delete charts[id];
        const canvas = document.getElementById(id);
        const stray = canvas && window.Chart && Chart.getChart ? Chart.getChart(canvas) : null;
        stray?.destroy();
    }

    function chart(id, config, isEmpty) {
        const canvas = document.getElementById(id);
        if (!window.Chart || !canvas) return;
        destroy(id);
        canvas.closest('.vx-chart')?.classList.toggle('is-empty', !!isEmpty);
        if (isEmpty) return;
        charts[id] = new Chart(canvas, config);
        watch(canvas.closest('.vx-chart'));
    }

    /** Repinta los gráficos al tamaño real de su caja (al mostrar la pestaña, cambiar el menú lateral, girar el celular…). */
    function resizeAll() {
        Object.values(charts).forEach(c => { try { c.resize(); } catch { /* gráfico ya destruido */ } });
    }
    let resizePending = false;
    const scheduleResize = () => {
        if (resizePending) return;
        resizePending = true;
        requestAnimationFrame(() => { resizePending = false; resizeAll(); });
    };
    const observer = typeof ResizeObserver === 'function' ? new ResizeObserver(scheduleResize) : null;
    const watched = new WeakSet();
    function watch(box) {
        if (!observer || !box || watched.has(box)) return;
        watched.add(box);
        observer.observe(box);
    }

    function legendRows(hostId, items, payment, colors) {
        const host = document.getElementById(hostId);
        if (!host) return;
        const total = items.reduce((s, x) => s + Number(x.Importe || 0), 0);
        host.innerHTML = items.length
            ? `<ul class="vx-legend">${items.slice(0, 8).map((x, i) => {
                const pct = total > 0 ? (Number(x.Importe || 0) / total * 100) : 0;
                const warn = payment && !x.Vinculado ? ' <em title="Este medio de pago del Excel no coincide con ninguno cargado en el sistema">medio no reconocido</em>' : '';
                return `<li><i class="vx-legend-dot" style="background:${colors[i % colors.length]}"></i><span class="vx-legend-name" title="${C.esc(x.Nombre)}">${C.esc(x.Nombre)}${warn}</span><strong>${C.money(x.Importe)}</strong><small>${pct.toLocaleString('es-AR', { maximumFractionDigits: 1 })}%</small></li>`;
            }).join('')}</ul>`
            : '<div class="vx-state-inline">No hay ventas en estas fechas.</div>';
    }

    function tooltipBase(t) {
        return {
            backgroundColor: t.tipBg, titleColor: t.tipText, bodyColor: t.tipText,
            padding: 10, cornerRadius: 8, boxPadding: 4, titleFont: { ...FONT, weight: '700' }, bodyFont: FONT
        };
    }

    function drawDaily(daily) {
        const t = theme();
        chart('chartDaily', {
            type: 'line',
            data: {
                labels: daily.map(x => C.date(x.Fecha)),
                datasets: [
                    { label: 'Venta neta', data: daily.map(x => x.VentaNeta), borderColor: t.line, backgroundColor: t.fill, fill: true, tension: 0.3, borderWidth: 2.5, pointRadius: daily.length > 45 ? 0 : 3, pointHoverRadius: 5, pointBackgroundColor: t.line, pointBorderColor: t.paper },
                    { label: 'Cobrado', data: daily.map(x => x.TotalCobrado), borderColor: t.second, backgroundColor: 'transparent', fill: false, tension: 0.3, borderWidth: 2, borderDash: [6, 4], pointRadius: 0, pointHoverRadius: 4, pointBackgroundColor: t.second }
                ]
            },
            options: {
                responsive: true, maintainAspectRatio: false,
                interaction: { mode: 'index', intersect: false },
                layout: { padding: { top: 4, right: 8 } },
                plugins: {
                    legend: { position: 'bottom', labels: { color: t.tick, font: FONT, usePointStyle: true, boxWidth: 8, boxHeight: 8, padding: 14 } },
                    tooltip: { ...tooltipBase(t), callbacks: { label: ctx => ` ${ctx.dataset.label}: ${C.money(ctx.parsed.y)}` } }
                },
                scales: {
                    x: { ticks: { color: t.tick, font: FONT, maxRotation: 0, autoSkip: true, autoSkipPadding: 18, callback(v) { return String(this.getLabelForValue(v)).split('/').slice(0, 2).join('/'); } }, grid: { display: false }, border: { display: false } },
                    y: { beginAtZero: true, ticks: { color: t.tick, font: FONT, maxTicksLimit: 6, callback: v => shortMoney(v) }, grid: { color: t.grid }, border: { display: false } }
                }
            }
        }, daily.length === 0);
    }

    function drawDoughnut(id, items, colors) {
        const t = theme();
        const total = items.reduce((s, x) => s + Number(x.Importe || 0), 0);
        chart(id, {
            type: 'doughnut',
            data: { labels: items.map(x => x.Nombre), datasets: [{ data: items.map(x => x.Importe), backgroundColor: colors, borderColor: t.paper, borderWidth: 2, hoverOffset: 6 }] },
            options: {
                responsive: true, maintainAspectRatio: false, cutout: '62%',
                layout: { padding: 6 },
                plugins: {
                    legend: { display: false },
                    tooltip: {
                        ...tooltipBase(t),
                        callbacks: {
                            label: ctx => {
                                const v = Number(ctx.parsed) || 0;
                                const pct = total > 0 ? (v / total * 100).toLocaleString('es-AR', { maximumFractionDigits: 1 }) : '0';
                                return ` ${ctx.label}: ${C.money(v)} (${pct}%)`;
                            }
                        }
                    }
                }
            }
        }, items.length === 0 || total <= 0);
    }

    function draw() {
        if (!last) return;
        const payColors = ['#43a047', '#2f7dff', '#f59e0b', '#26c6da', '#ef6c00', '#7aa7d9', '#8bc34a', '#90a4ae'];
        drawDaily(last.daily);
        drawDoughnut('chartChannels', last.channels, palette);
        drawDoughnut('chartPayments', last.payments, payColors);
        legendRows('channelRows', last.channels, false, palette);
        legendRows('paymentRows', last.payments, true, payColors);
    }

    async function load() {
        C.saveFilters(filters());
        C.state(state, 'loading', 'Armando los gráficos…');
        try {
            const q = C.query(filters());
            const [dashboard, daily, channels, payments] = await Promise.all([
                C.get('/Ventas/Dashboard?' + q), C.get('/Ventas/SerieDiaria?' + q),
                C.get('/Ventas/Canales?' + q), C.get('/Ventas/Medios?' + q)
            ]);
            if (state) { state.hidden = true; state.innerHTML = ''; }
            set('aVenta', C.money(dashboard.VentaNeta)); set('aGross', `Venta bruta ${C.money(dashboard.VentaBruta)}`);
            set('aTicket', C.money(dashboard.TicketPromedio)); set('aOps', `${Number(dashboard.Operaciones || 0).toLocaleString('es-AR')} ventas`);
            set('aSalon', C.money(dashboard.VentaSalon)); set('aOutside', `Fuera del salón ${C.money(dashboard.VentaFueraSalon)}`);
            set('aCollected', C.money(dashboard.TotalCobrado)); set('aAdjustments', `Diferencias de cobro ${C.money(dashboard.Ajustes)}`);
            last = { daily: daily || [], channels: channels || [], payments: payments || [] };
            draw();
            // La pestaña recién se mostró: asegura el tamaño correcto una vez pintado el layout.
            scheduleResize();
        } catch (e) {
            if (state) state.hidden = false;
            if (C.isSchemaError(e)) {
                C.state(state, 'empty', 'Todavía no hay datos para mostrar.', C.NOT_INSTALLED);
            } else {
                C.errorState(state, e, () => load(), 'No se pudieron armar los gráficos.');
            }
        }
    }

    async function boot() {
        if (booted) { load(); return; }
        booted = true;
        const saved = C.filters();
        await C.locales(local, saved.idLocal);
        const today = new Date(), prior = new Date(today);
        prior.setDate(today.getDate() - 30);
        if (desde) desde.value = saved.desde || C.isoDate(prior);
        if (hasta) hasta.value = saved.hasta || C.isoDate(today);
        form.addEventListener('submit', e => { e.preventDefault(); load(); });
        load();
    }

    document.addEventListener('DOMContentLoaded', () => {
        const panel = document.querySelector('[data-ventas-panel="analisis"]');
        if (panel && (panel.classList.contains('is-active') || !panel.hidden)) boot();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === 'analisis') {
                boot();
                scheduleResize();
                setTimeout(scheduleResize, 120);
            }
        });
        window.addEventListener('resize', scheduleResize);
        // Menú lateral que se abre/cierra o cambio de tema claro/oscuro.
        new MutationObserver(muts => {
            if (muts.some(m => m.target === document.documentElement && m.attributeName === 'data-theme')) draw();
            scheduleResize();
        }).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme', 'class', 'data-nav'] });
        new MutationObserver(scheduleResize).observe(document.body, { attributes: true, attributeFilter: ['class', 'data-nav'] });
    });
})();
