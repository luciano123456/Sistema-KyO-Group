(function () {
    'use strict';
    const C = window.VentasCore;
    if (!C) return;

    /* ---- Panel desplegable con toda la información de una venta ---- */
    const hasText = v => v != null && String(v).trim() !== '';
    const dateTime = v => {
        const d = new Date(v);
        return Number.isNaN(d.getTime()) ? '—' : d.toLocaleString('es-AR', { dateStyle: 'short', timeStyle: 'short' });
    };
    const day = v => {
        const d = new Date(v);
        return Number.isNaN(d.getTime()) ? '—' : d.toLocaleDateString('es-AR');
    };
    /** Muestra solo los datos que existen; `always` fuerza mostrar «—» en los datos principales. */
    function facts(list) {
        return list
            .filter(([, value, always]) => always || hasText(value))
            .map(([label, value]) => `<div><dt>${C.esc(label)}</dt><dd>${hasText(value) ? C.esc(value) : '—'}</dd></div>`)
            .join('');
    }
    const box = (icon, title, inner, extra) =>
        `<section class="vx-op-box${extra ? ' ' + extra : ''}"><h3><i class="fa ${icon}" aria-hidden="true"></i> ${C.esc(title)}</h3>${inner}</section>`;
    const SOURCE_LABELS = { fuentedetalle: 'Excel de ventas por ticket', fuenteconsolidada: 'Resumen diario' };

    function saleState(d) {
        return d.Anulada ? 'Anulada' : d.EsNotaCredito ? 'NotaCredito' : 'Activa';
    }

    function moneyBox(d) {
        const total = Number(d.Total || 0), paid = Number(d.ImporteCobrado || 0);
        const noPayData = !(d.Pagos || []).length && paid === 0;
        const diff = total - paid;
        const line = (label, value, cls) => `<div class="vx-op-line${cls ? ' ' + cls : ''}"><span>${C.esc(label)}</span><strong>${value}</strong></div>`;
        let diffHtml;
        if (noPayData) diffHtml = line('Diferencia', '—') + '<p class="vx-op-note">Este Excel no trae cuánto se cobró de esta venta.</p>';
        else if (Math.abs(diff) < 0.005) diffHtml = line('Diferencia', C.money(0), 'is-ok') + '<p class="vx-op-note vx-op-note--ok"><i class="fa fa-check" aria-hidden="true"></i> Se cobró todo el total.</p>';
        else diffHtml = line('Diferencia', C.money(diff), 'is-warn') +
            `<p class="vx-op-note vx-op-note--warn">Se cobró ${C.money(Math.abs(diff))} ${diff > 0 ? 'menos' : 'más'} que el total. Puede ser un descuento, una invitación o un redondeo.</p>`;
        return box('fa-usd', 'Importes',
            line('Subtotal', C.money(d.Subtotal)) +
            line('Descuentos', C.money(d.Descuento)) +
            line('Recargos', C.money(d.Recargo)) +
            line('Impuestos', C.money(d.Impuestos)) +
            line('Total', C.money(d.Total), 'is-total') +
            (d.TotalOrigen != null && Math.abs(Number(d.TotalOrigen) - total) >= 0.005 ? line('Total original del Excel', C.money(d.TotalOrigen)) : '') +
            line('Cobrado', noPayData ? '—' : C.money(paid)) +
            diffHtml, 'vx-op-box--money');
    }

    function paymentsBox(d) {
        const pays = d.Pagos || [];
        let inner;
        if (!pays.length) {
            inner = '<p class="vx-op-empty">No hay detalle de pagos para esta venta.</p>';
        } else {
            inner = `<ul class="vx-op-pays">${pays.map(p => {
                const ref = hasText(p.Referencia) && String(p.Referencia).trim().toLowerCase() !== String(p.Medio || '').trim().toLowerCase()
                    ? `<small>En el Excel figura como «${C.esc(p.Referencia)}»</small>` : '';
                const cur = p.Moneda && p.Moneda !== 'ARS' ? ` <em>${C.esc(p.Moneda)}</em>` : '';
                return `<li><span>${C.esc(p.Medio || 'Sin medio de pago')}${ref}</span><strong>${C.money(p.Importe)}${cur}</strong></li>`;
            }).join('')}</ul>`;
        }
        if (hasText(d.FormaPagoOriginal)) inner += `<p class="vx-op-note">Forma de pago original del Excel: <strong>${C.esc(d.FormaPagoOriginal)}</strong></p>`;
        if (hasText(d.TarjetaVip)) inner += `<p class="vx-op-note">Tarjeta: <strong>${C.esc(d.TarjetaVip)}</strong></p>`;
        return box('fa-credit-card', 'Formas de pago', inner);
    }

    function warningsBox(d) {
        const items = [];
        (d.Avisos || []).forEach(a => {
            const lvl = C.LEVELS[C.levelOf(a)];
            items.push(`<li><span class="vx-badge vx-badge--${lvl.css}">${C.esc(lvl.label)}</span><span>${C.esc(C.issueText(a))}</span></li>`);
        });
        (d.Ajustes || []).forEach(a => {
            const parts = [];
            if (a.ValorOriginal != null) parts.push(`precio original ${C.money(a.ValorOriginal)}`);
            if (a.ValorCobrado != null) parts.push(`cobrado ${C.money(a.ValorCobrado)}`);
            if (a.Diferencia != null) parts.push(`diferencia ${C.money(a.Diferencia)}`);
            const why = a.Categoria || a.Motivo;
            items.push(`<li><span class="vx-badge vx-badge--warn">Diferencia de cobro</span><span>${C.esc(parts.join(', ') || 'Hay una diferencia de cobro anotada.')}${why ? ` · Motivo: ${C.esc(why)}` : ''}${a.Estado ? ` · ${C.esc(C.label(a.Estado))}` : ''}</span></li>`);
        });
        if (d.Anulada) items.unshift(`<li><span class="vx-badge vx-badge--bad">Anulada</span><span>Esta venta está anulada${hasText(d.MotivoAnulacion) ? `: ${C.esc(d.MotivoAnulacion)}` : ''}${d.FechaAnulacion ? ` (${day(d.FechaAnulacion)})` : ''}.</span></li>`);
        return box('fa-bell-o', 'Avisos de esta venta',
            items.length ? `<ul class="vx-op-warns">${items.join('')}</ul>` : '<p class="vx-op-empty vx-op-empty--ok"><i class="fa fa-check" aria-hidden="true"></i> No hay avisos para esta venta.</p>');
    }

    function saleDetailHtml(d) {
        const source = SOURCE_LABELS[String(d.ImportacionTipoFuente || '').toLowerCase()] || d.ImportacionTipoFuente;
        const sameDay = day(d.FechaNegocio) === day(d.Fecha);
        const sale = facts([
            ['Fecha y hora', dateTime(d.Fecha), true],
            ['Día de la venta', sameDay ? '' : day(d.FechaNegocio)],
            ['Local', d.LocalNombre, true], ['Canal', d.Canal, true], ['Turno', d.Turno, true],
            ['Mesa', d.Mesa], ['Cubiertos', Number(d.Cubiertos || 0) > 0 ? Number(d.Cubiertos).toLocaleString('es-AR') : ''],
            ['N° de venta', d.IdVenta, true], ['Concepto', d.Concepto], ['Punto de venta', d.PuntoDeVenta], ['Identificador', d.Identificador]
        ]);
        const people = facts([
            ['Mozo / vendedor', d.Mozo], ['Cliente', d.Cliente], ['N° de cliente', d.IdCliente],
            ['Razón social', d.RazonSocial], ['Documento', d.NumeroDocumento],
            ['Tipo de comprobante', d.TipoComprobante], ['N° de comprobante', d.NroComp]
        ]);
        const origin = facts([
            ['Archivo', d.ImportacionArchivo, true], ['Tipo de archivo', source], ['Hoja', d.ImportacionHoja],
            ['Cargado el', d.ImportacionFecha ? dateTime(d.ImportacionFecha) : ''],
            ['Fila del Excel', d.NumeroFilaOrigen != null ? `Fila ${d.NumeroFilaOrigen}` : ''],
            ['Carga N°', d.IdImportacion ? `N° ${d.IdImportacion}` : '']
        ]);
        return `<div class="vx-op-panel">
            <div class="vx-op-head">
                <div class="vx-op-head-title"><strong>Venta N° ${C.esc(d.IdVenta)}</strong>${C.badge(saleState(d))}</div>
                <a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${Number(d.Id)}"><i class="fa fa-external-link" aria-hidden="true"></i> Abrir en página</a>
            </div>
            <div class="vx-op-grid">
                ${box('fa-file-text-o', 'Datos de la venta', `<dl class="vx-op-dl">${sale}</dl>`)}
                ${moneyBox(d)}
                ${paymentsBox(d)}
                ${people ? box('fa-user-o', 'Cliente y comprobante', `<dl class="vx-op-dl">${people}</dl>`) : ''}
                ${box('fa-shopping-basket', 'Productos', '<p class="vx-op-empty">Este Excel no trae el detalle de los productos vendidos. Solo trae el total de cada venta.</p>')}
                ${box('fa-file-excel-o', 'De dónde salió', `<dl class="vx-op-dl">${origin}</dl>`)}
                ${warningsBox(d)}
            </div>
        </div>`;
    }

    function initPanel(root) {
        const screen = root.dataset.ventasPanel;
        if (!['operaciones', 'conciliacion', 'ajustes', 'calidad'].includes(screen)) return;

        const body = root.querySelector('[data-role="rows"]');
        const issuesHost = root.querySelector('[data-role="issues"]');
        const state = root.querySelector('[data-role="state"]');
        const pager = root.querySelector('[data-role="pager"]');
        const form = root.querySelector('[data-role="filters"]');
        const local = root.querySelector('[data-role="local"]');
        const size = screen === 'calidad' ? 200 : 25;
        const localNames = new Map();
        let current = 1;

        function values() {
            return {
                idLocal: C.localId(local),
                desde: root.querySelector('[data-role="desde"]')?.value || '',
                hasta: root.querySelector('[data-role="hasta"]')?.value || '',
                estado: root.querySelector('[data-role="estado"]')?.value || '',
                severidad: root.querySelector('[data-role="severidad"]')?.value || '',
                buscar: root.querySelector('[data-role="buscar"]')?.value || ''
            };
        }

        function endpoint(pageNumber) {
            const v = values();
            if (screen === 'operaciones') return '/Ventas/OperacionesPaginadas?' + C.query({ pagina: pageNumber, tamano: size, ...v });
            if (screen === 'conciliacion') return '/Ventas/Conciliaciones?' + C.query(v);
            if (screen === 'ajustes') return '/Ventas/Ajustes?' + C.query({ pagina: pageNumber, tamano: size, ...v });
            return '/Ventas/Incidencias?' + C.query({ pagina: pageNumber, tamano: size, idLocal: v.idLocal, estado: v.estado, severidad: v.severidad });
        }

        function row(x) {
            if (screen === 'operaciones') {
                const id = Number(x.Id);
                return `<tr class="vx-op-row" data-op-id="${id}">
                    <td class="vx-op-chev"><button type="button" class="vx-op-toggle" data-op-toggle="${id}" aria-expanded="false" aria-controls="vxOpDetail${id}" aria-label="Ver todos los datos de la venta ${C.esc(x.IdVenta)}" title="Ver los datos de esta venta"><i class="fa fa-chevron-down" aria-hidden="true"></i></button></td>
                    <td data-label="Fecha">${C.date(x.Fecha)}</td><td data-label="Local">${C.esc(x.LocalNombre)}</td><td data-label="N° de venta">${C.esc(x.IdVenta)}</td><td data-label="Canal">${C.esc(x.Canal || '—')}</td><td data-label="Turno">${C.esc(x.Turno || '—')}</td><td class="text-end" data-label="Total">${C.money(x.Total)}</td><td data-label="Estado">${C.badge(saleState(x))}</td>
                    <td class="vx-op-open"><a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${id}">Ver</a></td></tr>`;
            }
            if (screen === 'conciliacion') return controlRow(x);
            return diffRow(x);
        }

        /* ---- Control diario ---- */
        const amount = v => v == null ? '<span class="vx-muted">—</span>' : C.money(v);
        function diffCell(v) {
            if (v == null) return '<span class="vx-muted">—</span>';
            const n = Number(v);
            const cls = Math.abs(n) < 0.005 ? 'is-ok' : Math.abs(n) <= 100 ? 'is-small' : 'is-bad';
            return `<span class="vx-amount ${cls}">${C.money(n)}</span>`;
        }
        function controlRow(x) {
            const ventas = Number(x.CantidadVentas || 0);
            const tickets = x.TotalDetalle == null
                ? '<span class="vx-muted">Sin tickets</span>'
                : `${C.money(x.TotalDetalle)}${ventas ? `<small class="vx-cell-sub">${ventas.toLocaleString('es-AR')} ${ventas === 1 ? 'venta' : 'ventas'}</small>` : ''}`;
            return `<tr><td data-label="Día">${C.date(x.PeriodoDesde)}</td><td data-label="Local">${C.esc(x.LocalNombre)}</td>
                <td class="text-end" data-label="Suma de tickets">${tickets}</td>
                <td class="text-end" data-label="Resumen diario">${amount(x.TotalSnapshot)}</td>
                <td class="text-end" data-label="Cierre Z">${amount(x.TotalCierreZ)}</td>
                <td class="text-end" data-label="Diferencia">${diffCell(x.DiferenciaDetalleSnapshot)}</td>
                <td data-label="Resultado">${C.badge(x.Estado)}</td></tr>`;
        }
        const chip = (label, value, cls) => `<div class="vx-sum-item${cls ? ' ' + cls : ''}"><small>${C.esc(label)}</small><strong>${value}</strong></div>`;
        const plural = (n, one, many) => `${Number(n).toLocaleString('es-AR')} ${n === 1 ? one : many}`;
        function controlSummary(data, items) {
            const withTickets = items.filter(x => x.TotalDetalle != null).length;
            const withSummary = items.filter(x => x.TotalSnapshot != null).length;
            let notice = '';
            if (!data.HayResumenDiario) {
                notice = `<div class="vx-notice" role="status"><i class="fa fa-info-circle" aria-hidden="true"></i>
                    <div><strong>Todavía no cargaste el resumen diario.</strong> Cargalo en «Cargar Excel» para comparar. Mientras tanto te mostramos lo que suman los tickets de cada día.</div>
                    <button type="button" class="btn btn-sm btn-outline-primary" data-vx-goto="importar">Ir a «Cargar Excel»</button></div>`;
            } else if (!withSummary) {
                notice = `<div class="vx-notice" role="status"><i class="fa fa-info-circle" aria-hidden="true"></i>
                    <div><strong>No hay resumen diario cargado para estas fechas${C.localId(local) ? ' y este local' : ''}.</strong> Probá con otras fechas o cargá el resumen diario en «Cargar Excel».</div></div>`;
            }
            return notice + `<div class="vx-sum">
                ${chip('Días con datos', plural(items.length, 'día', 'días'))}
                ${chip('Coinciden', plural(data.DiasCoinciden || 0, 'día', 'días'), 'is-ok')}
                ${chip('Con diferencia', plural(data.DiasConDiferencia || 0, 'día', 'días'), data.DiasConDiferencia ? 'is-bad' : '')}
                ${chip('Sin resumen para comparar', plural(data.DiasSinResumen || 0, 'día', 'días'), data.DiasSinResumen ? 'is-warn' : '')}
                ${chip('Suma de tickets', C.money(items.reduce((s, x) => s + Number(x.TotalDetalle || 0), 0)))}
                ${withTickets < items.length ? chip('Sin tickets', plural(items.length - withTickets, 'día', 'días'), 'is-warn') : ''}
            </div>`;
        }

        /* ---- Diferencias de cobro ---- */
        const pretty = s => {
            const t = String(s || '').trim();
            return t && t === t.toUpperCase() && /[A-ZÁÉÍÓÚÑ]/.test(t) ? t.charAt(0) + t.slice(1).toLowerCase() : t;
        };
        const fromTickets = x => String(x.Fuente || '').toLowerCase() === 'fuentedetalle';
        const CATEGORIES = {
            normal: 'Cobrada a $ 1 sin motivo anotado',
            direccion: 'Invitación de la dirección',
            familia: 'Invitación a familia',
            sushigift: 'Pagada con Sushi Gift (tarjeta de regalo)'
        };
        const titleCase = s => String(s || '').toLowerCase().replace(/(^|\s)\S/g, c => c.toUpperCase());
        /** Las reglas de la hoja CONTROL $1 vienen como «MESA IGUAL 1000» o «RAZONSOCIAL CONTIENE …». */
        function ruleText(raw) {
            const t = String(raw || '').trim();
            if (!t || /^(normal|ajuste importado)$/i.test(t)) return '';
            let m = t.match(/^mesa\s+igual\s+(.+)$/i);
            if (m) return `Mesa ${m[1].trim()}`;
            m = t.match(/^raz[oó]n\s*social\s+contiene\s+(.+)$/i);
            if (m) return `A nombre de ${titleCase(m[1].trim())}`;
            if (/^sushi\s*gift\s+es\s+si$/i.test(t)) return 'Se usó una Sushi Gift';
            return pretty(t);
        }
        function reasonOf(x) {
            if (fromTickets(x)) return x.Motivo || 'Diferencia entre el total con descuento y lo cobrado';
            const cat = String(x.Categoria || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/[^a-z0-9]/gi, '').toLowerCase();
            return CATEGORIES[cat] || pretty(x.Categoria) || ruleText(x.Motivo || x.Regla) || 'Sin motivo anotado';
        }
        const ruleOf = x => fromTickets(x) ? '' : ruleText(x.Motivo || x.Regla);
        const diffKey = x => `${fromTickets(x) ? 't' : 'r'}${x.Id ?? x.IdOperacion ?? ''}-${x.NumeroFilaOrigen ?? ''}`;
        const diffCache = new Map();
        function diffAmount(v) {
            if (v == null) return '<span class="vx-muted">—</span>';
            const n = Number(v);
            if (Math.abs(n) < 0.005) return C.money(0);
            return `<span class="vx-amount ${n > 0 ? 'is-bad' : 'is-small'}">${C.money(Math.abs(n))}</span><small class="vx-cell-sub">${n > 0 ? 'de menos' : 'de más'}</small>`;
        }
        function diffRow(x) {
            const key = diffKey(x);
            diffCache.set(key, x);
            const sale = x.IdOperacion
                ? `<a href="/Ventas/Detalle/${Number(x.IdOperacion)}" title="Abrir la venta">${C.esc(x.IdVentaOrigen || '—')}</a>`
                : C.esc(x.IdVentaOrigen || '—');
            return `<tr class="vx-op-row" data-diff-key="${C.esc(key)}">
                <td class="vx-op-chev"><button type="button" class="vx-op-toggle" data-diff-toggle aria-expanded="false" aria-label="Ver el detalle de esta diferencia" title="Ver el detalle"><i class="fa fa-chevron-down" aria-hidden="true"></i></button></td>
                <td data-label="Fecha">${C.date(x.Fecha)}</td>
                <td data-label="Local">${C.esc(x.LocalNombre || localNames.get(Number(x.IdLocal)) || '—')}</td>
                <td data-label="N° de venta">${sale}</td>
                <td data-label="Motivo">${C.esc(reasonOf(x))}<small class="vx-cell-sub">${ruleOf(x) ? C.esc(ruleOf(x)) + ' · ' : ''}${fromTickets(x) ? 'Excel por ticket' : 'Resumen diario (CONTROL $1)'}</small></td>
                <td class="text-end" data-label="Precio original">${amount(x.ValorOriginal)}</td>
                <td class="text-end" data-label="Cobrado">${amount(x.ValorCobrado)}</td>
                <td class="text-end" data-label="Diferencia">${diffAmount(x.Diferencia)}</td>
                <td data-label="Estado">${C.badge(x.Estado)}</td></tr>`;
        }
        function diffDetailHtml(x) {
            const line = (label, value) => `<div class="vx-op-line"><span>${C.esc(label)}</span><strong>${value}</strong></div>`;
            const n = Number(x.Diferencia || 0);
            const text = Math.abs(n) < 0.005 ? 'No hay diferencia.'
                : `Se cobró ${C.money(Math.abs(n))} ${n > 0 ? 'menos' : 'más'} de lo que correspondía.`;
            const origin = fromTickets(x)
                ? `Excel de ventas por ticket${x.NumeroFilaOrigen != null ? `, fila ${Number(x.NumeroFilaOrigen)}` : ''}`
                : `Resumen diario, hoja CONTROL $1${x.NumeroFilaOrigen != null ? `, fila ${Number(x.NumeroFilaOrigen)}` : ''}`;
            const money = [
                x.TotalVenta != null ? line('Total de la venta', C.money(x.TotalVenta)) : '',
                x.Descuento != null ? line('Descuento', C.money(x.Descuento)) : '',
                line(fromTickets(x) ? 'Precio original (total menos descuento)' : 'Precio original', amount(x.ValorOriginal)),
                line('Cobrado', amount(x.ValorCobrado)),
                line('Diferencia', amount(x.Diferencia == null ? null : Math.abs(n)))
            ].join('');
            const pct = x.Porcentaje == null ? null : Number(x.Porcentaje) * (Math.abs(Number(x.Porcentaje)) <= 1 ? 100 : 1);
            const extra = [
                ['Motivo', reasonOf(x)],
                ['Por qué se clasificó así', ruleOf(x)],
                ['De dónde sale', origin],
                ['Porcentaje', pct != null ? `${pct.toLocaleString('es-AR', { maximumFractionDigits: 2 })} %` : '']
            ].filter(([, v]) => v).map(([k, v]) => `<div><dt>${C.esc(k)}</dt><dd>${C.esc(v)}</dd></div>`).join('');
            return `<div class="vx-op-panel">
                <div class="vx-op-head">
                    <div class="vx-op-head-title"><strong>Venta N° ${C.esc(x.IdVentaOrigen || '—')}</strong>${C.badge(x.Estado)}</div>
                    ${x.IdOperacion ? `<a class="btn btn-sm btn-outline-primary" href="/Ventas/Detalle/${Number(x.IdOperacion)}"><i class="fa fa-external-link" aria-hidden="true"></i> Ver la venta</a>` : ''}
                </div>
                <div class="vx-op-grid">
                    <section class="vx-op-box vx-op-box--money"><h3><i class="fa fa-usd" aria-hidden="true"></i> Importes</h3>${money}
                        <p class="vx-op-note${Math.abs(n) < 0.005 ? ' vx-op-note--ok' : ' vx-op-note--warn'}">${C.esc(text)}</p></section>
                    <section class="vx-op-box"><h3><i class="fa fa-file-text-o" aria-hidden="true"></i> Por qué</h3><dl class="vx-op-dl">${extra}</dl>
                        ${x.IdOperacion ? '' : '<p class="vx-op-note">Esta venta no está en ningún Excel de ventas por ticket cargado, por eso no se puede abrir.</p>'}</section>
                </div></div>`;
        }
        function diffSummary(data) {
            const total = Number(data.Total || 0);
            return `<div class="vx-sum">
                ${chip('Ventas con diferencia', plural(total, 'venta', 'ventas'))}
                ${chip('Se cobró de menos', C.money(data.CobradoDeMenos || 0), Number(data.CobradoDeMenos) ? 'is-bad' : '')}
                ${chip('Se cobró de más', C.money(data.CobradoDeMas || 0), Number(data.CobradoDeMas) ? 'is-warn' : '')}
                ${chip('De dónde salen', `${plural(data.DesdeTickets || 0, 'del Excel por ticket', 'del Excel por ticket')} · ${plural(data.DesdeResumenDiario || 0, 'del resumen diario', 'del resumen diario')}`)}
            </div>`;
        }
        function toggleDiff(tr) {
            const open = tr.classList.contains('is-open');
            const next = tr.nextElementSibling?.classList.contains('vx-op-detail') ? tr.nextElementSibling : null;
            if (open) {
                tr.classList.remove('is-open');
                tr.querySelector('[data-diff-toggle]')?.setAttribute('aria-expanded', 'false');
                next?.remove();
                return;
            }
            const x = diffCache.get(tr.dataset.diffKey);
            if (!x) return;
            tr.classList.add('is-open');
            tr.querySelector('[data-diff-toggle]')?.setAttribute('aria-expanded', 'true');
            const panel = document.createElement('tr');
            panel.className = 'vx-op-detail';
            panel.innerHTML = `<td colspan="${root.querySelectorAll('thead th').length || 9}"><div class="vx-op-collapse is-open"><div class="vx-op-inner">${diffDetailHtml(x)}</div></div></td>`;
            tr.after(panel);
        }
        if (screen === 'ajustes' && body) {
            body.addEventListener('click', e => {
                if (e.target.closest('a')) return;
                const tr = e.target.closest('tr.vx-op-row');
                if (!tr || !body.contains(tr)) return;
                if (!e.target.closest('[data-diff-toggle]') && String(window.getSelection?.() || '')) return;
                toggleDiff(tr);
            });
        }

        let summaryHost = null;
        if ((screen === 'conciliacion' || screen === 'ajustes') && state) {
            summaryHost = document.createElement('div');
            summaryHost.className = 'vx-sum-host';
            summaryHost.dataset.role = 'summary';
            state.before(summaryHost);
        }

        const isOpen = x => String(x.Estado || '').toLowerCase() !== 'resuelta';
        function renderIssues(items) {
            issuesHost.innerHTML = C.issuesHtml(items, {
                itemAction: x => isOpen(x)
                    ? `<button type="button" class="btn btn-sm btn-outline-success" data-resolve="${Number(x.Id)}">Marcar como revisado</button>`
                    : `<span class="vx-issue-done"><i class="fa fa-check" aria-hidden="true"></i> Revisado</span>`,
                groupAction: g => {
                    const ids = g.items.filter(isOpen).map(x => Number(x.Id));
                    return ids.length > 1
                        ? `<button type="button" class="btn btn-sm btn-outline-success" data-resolve="${ids.join(',')}">Marcar los ${ids.length} como revisados</button>`
                        : '';
                }
            });
        }

        const CONTROL_PAGE = 62;
        function showControlPage(items, pageNumber) {
            const pages = Math.max(1, Math.ceil(items.length / CONTROL_PAGE));
            const p = Math.min(Math.max(1, pageNumber), pages);
            body.innerHTML = items.slice((p - 1) * CONTROL_PAGE, p * CONTROL_PAGE).map(row).join('');
            if (!pager) return;
            if (pages > 1) C.pager(pager, p, CONTROL_PAGE, items.length, n => showControlPage(items, n));
            else pager.innerHTML = '';
        }

        let requestSeq = 0;
        async function load(pageNumber) {
            const seq = ++requestSeq;
            current = pageNumber || 1;
            detailCache.clear();
            diffCache.clear();
            if (body) body.innerHTML = '';
            if (issuesHost) issuesHost.innerHTML = '';
            if (pager) pager.innerHTML = '';
            if (summaryHost) summaryHost.innerHTML = '';
            C.state(state, 'loading', 'Cargando…');
            C.saveFilters(values());
            try {
                const data = await C.get(endpoint(current));
                if (seq !== requestSeq) return;
                const items = Array.isArray(data) ? data : (data.Items || data.items || []);
                const total = Array.isArray(data) ? data.length : Number(data.Total ?? data.total ?? items.length);
                if (!items.length) {
                    if (screen === 'calidad') C.state(state, 'empty', 'No hay avisos para mostrar.', 'Cuando cargues un Excel, si encontramos algo para revisar va a aparecer acá.');
                    else if (screen === 'conciliacion') C.state(state, 'empty', 'No hay ventas cargadas para estas fechas.',
                        data.HayResumenDiario === false
                            ? 'Probá con otras fechas u otro local. Para comparar necesitás el Excel de ventas por ticket y el resumen diario; los dos se cargan en «Cargar Excel».'
                            : 'Probá con otras fechas u otro local, o cargá el Excel de ventas por ticket en «Cargar Excel».');
                    else if (screen === 'ajustes') C.state(state, 'empty', 'No hay diferencias de cobro para estos filtros.',
                        'Si cobraste todo al precio original, no aparece nada. Probá con otras fechas, otro local u otro estado.');
                    else C.state(state, 'empty', 'No hay resultados para estos filtros.', 'Probá con otras fechas u otro local. Si todavía no cargaste ventas, hacelo desde «Cargar Excel».');
                    return;
                }
                if (state) { state.hidden = true; state.innerHTML = ''; }
                if (summaryHost && screen === 'conciliacion') summaryHost.innerHTML = controlSummary(data, items);
                if (summaryHost && screen === 'ajustes') summaryHost.innerHTML = diffSummary(data);
                if (screen === 'calidad') renderIssues(items);
                else if (screen === 'conciliacion') showControlPage(items, 1);
                else body.innerHTML = items.map(row).join('');
                if (screen !== 'conciliacion' && pager) C.pager(pager, current, size, total, load);
            } catch (e) {
                if (seq !== requestSeq) return;
                if (C.isSchemaError(e)) {
                    C.state(state, 'empty', 'Todavía no hay datos de ventas.', C.NOT_INSTALLED);
                } else {
                    C.errorState(state, e, () => load(current), 'No se pudo cargar la información.');
                }
            }
        }

        /* ---- Fila desplegable (solo en la lista de ventas) ---- */
        const detailCache = new Map();   // id -> datos de la venta (se piden una sola vez)
        const reduceMotion = () => window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
        const colCount = () => root.querySelectorAll('thead th').length || 9;

        function closeDetail(tr, instant) {
            if (!tr) return;
            const toggle = tr.querySelector('[data-op-toggle]');
            const panelRow = tr.nextElementSibling?.classList.contains('vx-op-detail') ? tr.nextElementSibling : null;
            tr.classList.remove('is-open');
            toggle?.setAttribute('aria-expanded', 'false');
            if (!panelRow) return;
            const collapse = panelRow.querySelector('.vx-op-collapse');
            if (instant || reduceMotion() || !collapse) { panelRow.remove(); return; }
            collapse.classList.remove('is-open');
            setTimeout(() => panelRow.remove(), 260);
        }

        function paintDetail(panelRow, html) {
            const inner = panelRow.querySelector('.vx-op-inner');
            if (inner) inner.innerHTML = html;
        }

        async function fillDetail(id, panelRow) {
            const retry = `<button type="button" class="btn btn-sm btn-outline-secondary" data-op-retry="${id}">Probar de nuevo</button>`;
            try {
                if (!detailCache.has(id)) detailCache.set(id, await C.get('/Ventas/ObtenerOperacion?' + C.query({ id })));
                if (!panelRow.isConnected) return;
                paintDetail(panelRow, saleDetailHtml(detailCache.get(id)));
            } catch (err) {
                detailCache.delete(id);
                if (!panelRow.isConnected) return;
                paintDetail(panelRow, `<div class="vx-op-error" role="alert"><i class="fa fa-exclamation-triangle" aria-hidden="true"></i><span>${C.esc(err.message || 'No se pudo cargar la venta.')}</span>${retry}</div>`);
            }
        }

        function openDetail(tr) {
            const id = Number(tr.dataset.opId);
            body.querySelectorAll('tr.vx-op-row.is-open').forEach(other => { if (other !== tr) closeDetail(other, true); });
            tr.classList.add('is-open');
            tr.querySelector('[data-op-toggle]')?.setAttribute('aria-expanded', 'true');
            const panelRow = document.createElement('tr');
            panelRow.className = 'vx-op-detail';
            panelRow.id = `vxOpDetail${id}`;
            const cached = detailCache.get(id);
            panelRow.innerHTML = `<td colspan="${colCount()}"><div class="vx-op-collapse"><div class="vx-op-inner" aria-live="polite">${cached ? saleDetailHtml(cached)
                : '<div class="vx-op-loading"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i> Cargando los datos de la venta…</div>'}</div></div></td>`;
            tr.after(panelRow);
            const collapse = panelRow.querySelector('.vx-op-collapse');
            if (reduceMotion()) collapse.classList.add('is-open');
            else requestAnimationFrame(() => requestAnimationFrame(() => collapse.classList.add('is-open')));
            if (!cached) fillDetail(id, panelRow);
        }

        function toggleDetail(tr) {
            if (tr.classList.contains('is-open')) closeDetail(tr);
            else openDetail(tr);
        }

        if (screen === 'operaciones' && body) {
            body.addEventListener('click', e => {
                const retryBtn = e.target.closest('[data-op-retry]');
                if (retryBtn) {
                    const panelRow = retryBtn.closest('tr.vx-op-detail');
                    paintDetail(panelRow, '<div class="vx-op-loading"><i class="fa fa-spinner fa-spin" aria-hidden="true"></i> Cargando los datos de la venta…</div>');
                    fillDetail(Number(retryBtn.dataset.opRetry), panelRow);
                    return;
                }
                const tr = e.target.closest('tr.vx-op-row');
                if (!tr || !body.contains(tr)) return;
                if (e.target.closest('a, .vx-op-open')) return;                       // el botón «Ver» sigue abriendo la página
                if (!e.target.closest('[data-op-toggle]') && String(window.getSelection?.() || '')) return; // no cerrar si está seleccionando texto
                toggleDetail(tr);
            });
        }

        root.addEventListener('click', async e => {
            const button = e.target.closest('[data-resolve]');
            if (!button) return;
            e.preventDefault();
            button.disabled = true;
            try {
                for (const id of button.dataset.resolve.split(',')) {
                    await C.get('/Ventas/ResolverIncidencia/' + Number(id), { method: 'POST', body: JSON.stringify({ Estado: 'Resuelta' }) });
                }
                await load(current);
            } catch (err) {
                button.disabled = false;
                if (window.errorModal) errorModal(err.message);
            }
        });

        let loaded = false;
        async function ensure() {
            if (loaded) return;
            loaded = true;
            form?.addEventListener('submit', e => { e.preventDefault(); load(1); });
            try {
                const saved = C.filters();
                if (local) {
                    const list = await C.locales(local, saved.idLocal);
                    list.forEach(x => localNames.set(Number(x.Id), x.Nombre));
                }
                const map = {
                    desde: saved.desde, hasta: saved.hasta, estado: saved.estado,
                    severidad: saved.severidad, buscar: saved.buscar
                };
                Object.entries(map).forEach(([role, val]) => {
                    const el = root.querySelector(`[data-role="${role}"]`);
                    if (!el || val == null || val === '') return;
                    if (el.tagName === 'SELECT' && ![...el.options].some(o => o.value === val)) return;
                    el.value = val;
                });
                if (screen === 'conciliacion') {
                    const desde = root.querySelector('[data-role="desde"]');
                    const hasta = root.querySelector('[data-role="hasta"]');
                    const today = new Date(), prior = new Date(today);
                    prior.setDate(today.getDate() - 30);
                    if (hasta && !hasta.value) hasta.value = C.isoDate(today);
                    if (desde && !desde.value) desde.value = C.isoDate(prior);
                }
            } finally {
                load(1);
            }
        }

        if (root.classList.contains('is-active') || !root.hidden) ensure();
        window.addEventListener('vx:section', ev => {
            if (ev.detail?.name === screen) ensure();
        });
    }

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll('[data-ventas-panel]').forEach(initPanel);
    });
})();
