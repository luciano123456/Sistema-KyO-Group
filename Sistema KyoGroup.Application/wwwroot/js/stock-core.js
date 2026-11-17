window.KyoStock = window.KyoStock || {
    fmt(n) {
        return new Intl.NumberFormat('es-AR', { maximumFractionDigits: 2 }).format(Number(n || 0));
    },
    render(data, type, row) {
        if (type !== 'display') return row?.Stock ?? data ?? 0;
        const min = Number(row?.StockMinimo || 0);
        const stock = Number(row?.Stock ?? data ?? 0);
        const alerta = row?.StockAlerta || row?.Alerta || (stock <= 0 ? 'sin' : 'ok');
        const tone = stock < 0 ? 'sin' : stock === 0 ? 'cero' : alerta === 'bajo' ? 'bajo' : 'ok';
        const cls = 'stk-pill stk-pill--' + tone;
        const ico = alerta === 'sin' ? 'times-circle' : alerta === 'bajo' ? 'exclamation-triangle' : 'check-circle';
        const hint = alerta === 'sin' ? 'Sin stock' : alerta === 'bajo' ? `Bajo mínimo (${this.fmt(min)})` : 'OK';
        return `<span class="${cls}" title="${hint}"><i class="fa fa-${ico}"></i>${this.fmt(stock)}</span>`;
    }
};
