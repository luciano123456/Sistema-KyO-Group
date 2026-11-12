window.KyoStock = window.KyoStock || {
    fmt(n) {
        return new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(Number(n || 0));
    },
    render(data, type, row) {
        if (type !== 'display') return row?.Stock ?? data ?? 0;
        const alerta = row?.StockAlerta || row?.Alerta || (Number(row?.Stock || 0) <= 0 ? 'sin' : 'ok');
        const min = Number(row?.StockMinimo || 0);
        const stock = Number(row?.Stock ?? data ?? 0);
        const cls = alerta === 'sin' ? 'stk-pill stk-pill--sin' : alerta === 'bajo' ? 'stk-pill stk-pill--bajo' : 'stk-pill stk-pill--ok';
        const ico = alerta === 'sin' ? 'times-circle' : alerta === 'bajo' ? 'exclamation-triangle' : 'check-circle';
        const hint = alerta === 'sin' ? 'Sin stock' : alerta === 'bajo' ? `Bajo mínimo (${this.fmt(min)})` : 'OK';
        return `<span class="${cls}" title="${hint}"><i class="fa fa-${ico}"></i>${this.fmt(stock)}</span>`;
    }
};
