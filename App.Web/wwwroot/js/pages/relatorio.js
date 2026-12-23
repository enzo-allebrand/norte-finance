// Relatório do extrato: filtros (vindos do extrato pela query string ou atalhos de período), totais, gráfico
// de barras por categoria, mês a mês e lista. Imprimir/PDF pelo navegador (CSS @media print) e CSV local.
let relatorioAtual = null;
const sequenciaRelatorios = criarSequenciaBuscas();

$(function () {
    const qs = new URLSearchParams(window.location.search);
    ['dataInicio', 'dataFim', 'tipo', 'busca'].forEach(chave => $('#' + chave).val(qs.get(chave) || ''));
    if (qs.has('semTransferencias')) {
        $('#semTransferencias').prop('checked', qs.get('semTransferencias') === 'true');
    }
    if (!qs.get('dataInicio') && !qs.get('dataFim') && !qs.get('contaId') && !qs.get('categoriaId')) {
        aplicarPeriodo('mes', false);
    }

    $('[data-periodo]').on('click', function () {
        aplicarPeriodo(String($(this).data('periodo')), true);
    });
    $('#dataInicio, #dataFim').on('change', () => $('[data-periodo]').removeClass('active'));
    $('#btnGerar').on('click', gerar);
    $('#busca').on('keyup', evento => { if (evento.key === 'Enter') gerar(); });
    $('#btnImprimir').on('click', () => window.print());
    $('#btnCsv').on('click', baixarCsv);

    carregarFiltros(qs.get('contaId'), qs.get('categoriaId'));
});

async function carregarFiltros(contaId, categoriaId) {
    try {
        const [contas, categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
        $('#contaId').append(contas.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join('')).val(contaId || '');
        $('#categoriaId').append(categorias.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join('')).val(categoriaId || '');
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas e categorias.');
    }
    gerar();
}

function isoData(data) {
    const deslocamento = data.getTimezoneOffset() * 60000;
    return new Date(data.getTime() - deslocamento).toISOString().slice(0, 10);
}

function aplicarPeriodo(periodo, gerarAgora) {
    const hoje = new Date();
    let inicio = '';
    let fim = '';

    switch (periodo) {
        case 'mes':
            inicio = isoData(new Date(hoje.getFullYear(), hoje.getMonth(), 1));
            fim = isoData(new Date(hoje.getFullYear(), hoje.getMonth() + 1, 0));
            break;
        case 'mes-passado':
            inicio = isoData(new Date(hoje.getFullYear(), hoje.getMonth() - 1, 1));
            fim = isoData(new Date(hoje.getFullYear(), hoje.getMonth(), 0));
            break;
        case '3-meses':
            inicio = isoData(new Date(hoje.getFullYear(), hoje.getMonth() - 2, 1));
            fim = isoData(new Date(hoje.getFullYear(), hoje.getMonth() + 1, 0));
            break;
        case 'ano':
            inicio = isoData(new Date(hoje.getFullYear(), 0, 1));
            fim = isoData(new Date(hoje.getFullYear(), 11, 31));
            break;
    }

    $('#dataInicio').val(inicio);
    $('#dataFim').val(fim);
    $('[data-periodo]').each(function () {
        $(this).toggleClass('active', $(this).data('periodo') === periodo);
    });

    if (gerarAgora) {
        gerar();
    }
}

function filtroAtual() {
    return {
        dataInicio: $('#dataInicio').val(),
        dataFim: $('#dataFim').val(),
        contaId: $('#contaId').val(),
        categoriaId: $('#categoriaId').val(),
        tipo: $('#tipo').val(),
        busca: $('#busca').val(),
        semTransferencias: $('#semTransferencias').is(':checked')
    };
}

async function gerar() {
    limparAlertas('#alertas');
    $('#carregando').oculto(false);
    $('#btnGerar, #btnImprimir, #btnCsv').prop('disabled', true);

    const filtro = filtroAtual();
    // Mantém a URL com os filtros (recarregar ou compartilhar o link reabre o mesmo relatório).
    const params = new URLSearchParams();
    Object.entries(filtro).forEach(([chave, valor]) => {
        if (valor !== '' && valor !== false && valor !== null) params.append(chave, String(valor));
    });
    window.history.replaceState(null, '', '/relatorio' + (params.toString() ? '?' + params.toString() : ''));

    const geracao = sequenciaRelatorios.proxima();
    try {
        const relatorio = await Relatorio_Extrato(filtro);
        if (!sequenciaRelatorios.ehUltima(geracao)) {
            return;
        }
        relatorioAtual = relatorio;
        renderizar(relatorioAtual);
        $('#btnImprimir, #btnCsv').prop('disabled', relatorioAtual.quantidade === 0);
    } catch (erro) {
        if (sequenciaRelatorios.ehUltima(geracao)) {
            $('#relatorio').oculto(true);
            mostrarErroApi('#alertas', erro, 'Não foi possível gerar o relatório.');
        }
    } finally {
        if (sequenciaRelatorios.ehUltima(geracao)) {
            $('#carregando').oculto(true);
            $('#btnGerar').prop('disabled', false);
        }
    }
}

function descreverFiltros(r) {
    const chips = [];
    if (r.dataInicio || r.dataFim) {
        chips.push(`Período: ${r.dataInicio ? formatarData(r.dataInicio) : 'início'} a ${r.dataFim ? formatarData(r.dataFim) : 'hoje'}`);
    } else {
        chips.push('Todo o período');
    }
    if (r.conta) chips.push(`Conta: ${r.conta}`);
    if (r.categoria) chips.push(`Categoria: ${r.categoria}`);
    if (r.tipo) chips.push(r.tipo);
    if (r.busca) chips.push(`Busca: "${r.busca}"`);
    if (r.semTransferencias) chips.push('Sem transferências');
    return chips;
}

function renderizar(r) {
    $('#relatorio').oculto(false);
    $('#filtrosAplicados').html(descreverFiltros(r).map(c => `<span class="badge">${escaparHTML(c)}</span>`).join(''));
    $('#geradoEm').text(`Gerado em ${formatarDataHora(r.geradoEm)}`);

    $('#totalReceitas').text('+' + formatarMoeda(r.totalReceitas));
    $('#totalDespesas').text('-' + formatarMoeda(r.totalDespesas));
    $('#saldo').text(formatarMoeda(r.saldo)).toggleClass('positive', r.saldo > 0).toggleClass('negative', r.saldo < 0);

    const vazio = r.quantidade === 0;
    $('#vazio').oculto(!vazio);
    $('#conteudo').oculto(vazio);
    if (vazio) {
        return;
    }

    $('#barrasDespesas').html(htmlBarras(r.porCategoria.filter(c => c.tipo === 'D'), 'Nenhuma saída no período.'));
    $('#barrasReceitas').html(htmlBarras(r.porCategoria.filter(c => c.tipo === 'R'), 'Nenhuma entrada no período.'));

    $('#secaoMeses').oculto(r.porMes.length < 2);
    $('#tabelaMeses').html(r.porMes.map(m => `
        <tr>
            <td>${nomeMes(m.mes)}</td>
            <td class="num positive">${formatarMoeda(m.receitas)}</td>
            <td class="num negative">${formatarMoeda(m.despesas)}</td>
            <td class="num ${m.saldo < 0 ? 'negative' : ''}">${formatarMoeda(m.saldo)}</td>
        </tr>`).join(''));

    $('#quantidade').text(r.quantidade);
    $('#tabelaLancamentos').html(r.lancamentos.map(t => {
        const receita = t.tipo === 'R';
        return `
            <tr>
                <td class="col-data">${formatarData(t.dataTransacao)}</td>
                <td class="descricao">${escaparHTML(t.descricao)}</td>
                <td class="col-categoria">${escaparHTML(t.categoriaDescricao)}</td>
                <td class="col-conta">${escaparHTML(t.contaDescricao)}</td>
                <td class="num col-valor ${receita ? 'positive' : 'negative'}">${receita ? '+' : '-'} ${formatarMoeda(t.valor)}</td>
                <td class="col-meta">${formatarData(t.dataTransacao)} · ${escaparHTML(t.categoriaDescricao)} · ${escaparHTML(t.contaDescricao)}</td>
            </tr>`;
    }).join(''));
    $('#rodapeSaldo').text(formatarMoeda(r.saldo)).toggleClass('negative', r.saldo < 0);
}

function htmlBarras(categorias, textoVazio) {
    if (categorias.length === 0) {
        return `<p class="empty-inline" style="padding: 0;">${textoVazio}</p>`;
    }

    return categorias.map(c => `
        <div class="categoria-barra-linha">
            <span class="nome">${escaparHTML(c.categoria)} <span class="muted">· ${String(c.percentual).replace('.', ',')}%</span></span>
            <span class="valor num">${formatarMoeda(c.total)}</span>
            <div class="categoria-barra-trilho" role="img" aria-label="${escaparHTML(c.categoria)}: ${String(c.percentual).replace('.', ',')}%">
                <div class="categoria-barra-preenchida${c.tipo === 'R' ? ' receita' : ''}" style="width: ${Math.max(Number(c.percentual), 1)}%"></div>
            </div>
        </div>`).join('');
}

const NOMES_MESES = ['jan', 'fev', 'mar', 'abr', 'mai', 'jun', 'jul', 'ago', 'set', 'out', 'nov', 'dez'];

// "2026-03" -> "mar/2026"
function nomeMes(aaaamm) {
    const [ano, mes] = aaaamm.split('-');
    return `${NOMES_MESES[Number(mes) - 1]}/${ano}`;
}

/* ===== CSV (Excel em português: ";" e vírgula decimal) ===== */

function campoCsv(valor) {
    const texto = String(valor ?? '');
    return /[";\r\n]/.test(texto) ? `"${texto.replace(/"/g, '""')}"` : texto;
}

function baixarCsv() {
    if (!relatorioAtual) {
        return;
    }

    const linhas = [['Data', 'Descrição', 'Tipo', 'Categoria', 'Conta', 'Valor', 'Transferência', 'Fixo'].join(';')];
    relatorioAtual.lancamentos.forEach(t => {
        const valor = (t.tipo === 'R' ? 1 : -1) * Number(t.valor);
        linhas.push([
            formatarDataHora(t.dataTransacao),
            t.descricao,
            t.tipo === 'R' ? 'Entrada' : 'Saída',
            t.categoriaDescricao,
            t.contaDescricao,
            valor.toFixed(2).replace('.', ','),
            t.transferenciaId ? 'Sim' : 'Não',
            t.lancamentoFixoId ? 'Sim' : 'Não'
        ].map(campoCsv).join(';'));
    });

    // BOM para o Excel abrir os acentos certos.
    const blob = new Blob(['﻿' + linhas.join('\r\n')], { type: 'text/csv;charset=utf-8' });
    const link = document.createElement('a');
    const sufixo = [relatorioAtual.dataInicio, relatorioAtual.dataFim].filter(Boolean).join('_a_') || 'completo';
    link.href = URL.createObjectURL(blob);
    link.download = `extrato-norte-${sufixo}.csv`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}
