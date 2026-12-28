// Painel: gráficos do mês atual (fixos) e do período escolhido.
const MAXIMO_CATEGORIAS = 8;
const sequenciaPainel = criarSequenciaBuscas();
let mesesPainel = 6;

const MESES_ESTIMATIVA = 24;
const ORIGENS_ESTIMATIVA = { fixo: 'Lançamento fixo', fatura: 'Fatura do cartão', conta: 'Conta a pagar' };
const sequenciaEstimativa = criarSequenciaBuscas();
let mesEstimativa = hojeIso().slice(0, 7);

$(function () {
    $('[data-meses]').on('click', function () {
        mesesPainel = Number($(this).data('meses'));
        carregarPainel();
    });
    $('#btnEstimativaAnterior').on('click', () => mudarMesEstimativa(-1));
    $('#btnEstimativaSeguinte').on('click', () => mudarMesEstimativa(1));
    carregarPainel();
    carregarLimites();
    carregarEstimativa();
});

async function carregarPainel() {
    $('[data-meses]').each(function () {
        const ativo = Number($(this).data('meses')) === mesesPainel;
        $(this).toggleClass('active', ativo).attr('aria-pressed', String(ativo));
    });

    // Troca de período: o desenho anterior fica esmaecido até o novo chegar.
    $('#blocoPeriodo').addClass('atualizando');
    const busca = sequenciaPainel.proxima();
    try {
        const painel = await Painel_Obter(mesesPainel);
        if (!sequenciaPainel.ehUltima(busca)) {
            return;
        }
        $('#conteudoPainel').oculto(false);
        renderizarMes(painel);
        renderizarPeriodo(painel);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar o painel.');
    } finally {
        if (sequenciaPainel.ehUltima(busca)) {
            $('#carregando').oculto(true);
            $('#blocoPeriodo').removeClass('atualizando');
        }
    }
}

async function carregarLimites() {
    try {
        const limites = await Orcamento_Listar();
        $('#semLimites').oculto(limites.length > 0);
        $('#listaLimites').html(limites.map(o => `
            <div class="categoria-barra-linha">
                <span class="nome">${escaparHTML(o.categoriaDescricao)}</span>
                <span class="valor num">${formatarMoeda(o.gasto)} de ${formatarMoeda(o.valor)}</span>
                ${htmlBarraLimite(o)}
            </div>`).join(''));
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar os limites.');
    }
}

/* ===== Gasto estimado ===== */

function mudarMesEstimativa(passo) {
    mesEstimativa = somarMeses(mesEstimativa, passo);
    carregarEstimativa();
}

async function carregarEstimativa() {
    $('#mesEstimativa').text(formatarMesExtenso(mesEstimativa));
    $('#btnEstimativaSeguinte').prop('disabled', mesEstimativa >= somarMeses(hojeIso().slice(0, 7), MESES_ESTIMATIVA));
    const busca = sequenciaEstimativa.proxima();
    try {
        const estimativa = await Painel_Estimativa(mesEstimativa);
        if (sequenciaEstimativa.ehUltima(busca)) {
            renderizarEstimativa(estimativa);
        }
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar o gasto estimado.');
    }
}

function renderizarEstimativa(e) {
    $('#totalEstimativa').text(formatarMoeda(e.total));
    $('#partesEstimativa').html([
        ['Lançamentos fixos', e.totalFixos],
        ['Fatura do cartão', e.totalFaturas],
        ['Contas a pagar', e.totalContasPagar]
    ].map(([rotulo, valor]) => `<div><dt>${rotulo}</dt><dd class="num">${formatarMoeda(valor)}</dd></div>`).join(''));

    $('#detalheEstimativa').oculto(e.itens.length === 0);
    $('#listaEstimativa').html(e.itens.map(i => htmlLinhaFeed({
        icone: htmlIconeTransacao({ tipo: 'D' }),
        titulo: i.descricao,
        meta: `${ORIGENS_ESTIMATIVA[i.origem]} · ${i.data < e.mes ? 'venceu em ' : ''}${formatarData(i.data)}`,
        valor: formatarMoeda(i.valor)
    })).join(''));
}

/* ===== Este mês ===== */

function renderizarMes(p) {
    const atual = p.acumuladoMesAtual;
    const anterior = p.acumuladoMesAnterior;
    const gasto = atual[atual.length - 1];
    const mesmoDia = anterior[Math.min(atual.length, anterior.length) - 1];
    const diferenca = gasto - mesmoDia;
    $('#resumoRitmo').text(`${formatarMoeda(gasto)} até hoje. ` + (diferenca === 0
        ? 'Igual ao mesmo dia do mês anterior.'
        : `${formatarMoeda(Math.abs(diferenca))} ${diferenca > 0 ? 'a mais' : 'a menos'} que no mesmo dia do mês anterior.`));

    const dias = Array.from({ length: Math.max(diasNoMes(p.fim), anterior.length) }, (_, i) => String(i + 1));
    desenharGrafico('#graficoRitmo', {
        forma: 'linhas',
        descricao: 'Gasto acumulado por dia, mês atual e anterior',
        rotuloEixo: 'Dia',
        rotulos: dias,
        titulos: dias.map(d => `Dia ${d}`),
        series: [
            { nome: 'Mês anterior', cor: 'var(--serie-neutra)', valores: anterior },
            { nome: 'Este mês', cor: 'var(--serie-saida)', valores: atual }
        ]
    });
}

function diasNoMes(iso) {
    const [ano, mes] = iso.split('-').map(Number);
    return new Date(Date.UTC(ano, mes, 0)).getUTCDate();
}

/* ===== Período ===== */

function renderizarPeriodo(p) {
    const sobra = Number(p.totalReceitas) - Number(p.totalDespesas);
    $('#numerosPainel').html([
        ['Entradas', formatarMoeda(p.totalReceitas)],
        ['Saídas', formatarMoeda(p.totalDespesas)],
        [sobra >= 0 ? 'Sobrou' : 'Faltou', formatarMoeda(Math.abs(sobra)) + (p.percentualPoupado > 0 ? ` (${formatarPercentual(p.percentualPoupado)})` : '')],
        ['Gasto médio por dia', formatarMoeda(p.mediaDiaria)]
    ].map(([rotulo, valor]) => `<div class="card painel-numero"><span class="muted">${rotulo}</span><strong>${escaparHTML(valor)}</strong></div>`).join(''));

    // Um mês só não tem evolução para mostrar.
    $('#cartaoMeses, #cartaoSaldo').oculto(p.meses.length < 2);
    if (p.meses.length >= 2) {
        const rotulos = p.meses.map(m => formatarMesAno(m.mes));
        const comum = { rotuloEixo: 'Mês', rotulos: rotulos.map(r => r.slice(0, 3)), titulos: rotulos };
        desenharGrafico('#graficoMeses', {
            ...comum,
            forma: 'barras',
            descricao: 'Entradas e saídas por mês',
            series: [
                { nome: 'Entradas', cor: 'var(--serie-entrada)', valores: p.meses.map(m => m.receitas) },
                { nome: 'Saídas', cor: 'var(--serie-saida)', valores: p.meses.map(m => m.despesas) }
            ]
        });
        desenharGrafico('#graficoSaldo', {
            ...comum,
            forma: 'linhas',
            descricao: 'Saldo no fim de cada mês',
            series: [{ nome: 'Saldo', cor: 'var(--serie-entrada)', valores: p.meses.map(m => m.saldo) }]
        });
    }

    renderizarCategorias(p);

    $('#semMaiores').oculto(p.maioresGastos.length > 0);
    $('#listaMaiores').html(p.maioresGastos.map(t => htmlLinhaFeed({
        icone: htmlIconeTransacao(t),
        titulo: t.descricao,
        meta: `${t.categoriaDescricao} · ${formatarData(t.dataTransacao)}`,
        valor: formatarMoeda(t.valor)
    })).join(''));
}

function renderizarCategorias(p) {
    let categorias = p.categorias;
    if (categorias.length > MAXIMO_CATEGORIAS) {
        const resto = categorias.slice(MAXIMO_CATEGORIAS - 1);
        categorias = categorias.slice(0, MAXIMO_CATEGORIAS - 1).concat({
            categoria: `Outras (${resto.length})`,
            total: resto.reduce((soma, c) => soma + Number(c.total), 0),
            percentual: resto.reduce((soma, c) => soma + Number(c.percentual), 0)
        });
    }

    const maior = Math.max(...categorias.map(c => Number(c.total)), 1);
    const periodo = { dataInicio: p.inicio, dataFim: p.fim };
    $('#semGastos').oculto(categorias.length > 0);
    $('#listaCategorias').html(categorias.map(c => {
        const nome = escaparHTML(c.categoria);
        const link = c.categoriaId
            ? `<a class="nome link-discreto" href="/relatorio${escaparHTML(montarQueryString({ ...periodo, categoriaId: c.categoriaId, tipo: 'D' }))}">${nome}</a>`
            : `<span class="nome">${nome}</span>`;
        return `
            <div class="categoria-barra-linha">
                ${link}
                <span class="valor num">${formatarMoeda(c.total)} <span class="muted">${formatarPercentual(c.percentual)}</span></span>
                <div class="categoria-barra-trilho"><div class="categoria-barra-preenchida saida" style="width: ${(c.total / maior) * 100}%"></div></div>
            </div>`;
    }).join(''));
}
