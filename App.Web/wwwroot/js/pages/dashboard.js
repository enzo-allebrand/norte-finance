// Tela inicial: saldo total, entradas/saídas, contas e últimas movimentações.
const CHAVE_OCULTAR_VALORES = 'norte_hide_values';
const VALOR_OCULTO = 'R$ •••••';

let resumoAtual = null;
let ocultarValores = lerArmazenado(CHAVE_OCULTAR_VALORES) === '1';

$(function () {
    $('#btnOcultarValores').on('click', alternarOcultarValores);
    $('#btnAtualizar').on('click', carregarResumo);
    atualizarBotaoOcultar();
    carregarResumo();
});

async function carregarResumo() {
    limparAlertas('#alertas');
    $('#btnAtualizar').prop('disabled', true);
    if (!resumoAtual) {
        $('#carregando').oculto(false);
    }

    try {
        resumoAtual = await Dashboard_Resumo();
        renderizarResumo();
        $('#conteudoResumo').oculto(false);
    } catch (erro) {
        const mensagem = extrairMensagemErro(erro, 'Erro ao carregar o resumo financeiro.');
        mostrarAlerta('#alertas', 'error', mensagem, { texto: 'Tentar novamente', onClick: carregarResumo });
    } finally {
        $('#carregando').oculto(true);
        $('#btnAtualizar').prop('disabled', false);
    }
}

function valorVisivel(valor) {
    return ocultarValores ? VALOR_OCULTO : formatarMoeda(valor);
}

function renderizarResumo() {
    const r = resumoAtual;
    if (!r) {
        return;
    }

    $('#saldoGeral')
        .text(valorVisivel(r.saldoGeral))
        .toggleClass('negative', !ocultarValores && r.saldoGeral < 0)
        .toggleClass('balance-masked', ocultarValores);
    $('#totalReceitas').text(valorVisivel(r.totalReceitas));
    $('#totalDespesas').text(valorVisivel(r.totalDespesas));

    const total = Number(r.totalReceitas) + Number(r.totalDespesas);
    $('#barraFluxo').oculto(total <= 0);
    $('#barraFluxoEntradas').css('width', total > 0 ? `${(Number(r.totalReceitas) / total) * 100}%` : '0');

    const atencao = r.contasPagar.map(htmlContaVencendo).concat(r.orcamentosEmAlerta.map(htmlLimiteEmAlerta));
    $('#blocoAtencao').oculto(atencao.length === 0);
    $('#listaAtencao').html(atencao.join(''));

    $('#semContas').oculto(r.contas.length > 0);
    $('#listaContas').oculto(r.contas.length === 0).html(r.contas.map(htmlConta).join(''));

    $('#semMovimentacoes').oculto(r.ultimasTransacoes.length > 0);
    $('#listaUltimas').oculto(r.ultimasTransacoes.length === 0).html(r.ultimasTransacoes.map(htmlMovimentacao).join(''));
}

function htmlContaVencendo(c) {
    return htmlLinhaFeed({
        icone: htmlIconeTransacao({ tipo: 'D' }),
        titulo: c.descricao,
        href: '/contas-a-pagar',
        etiquetas: htmlEtiquetaVencimento(c),
        meta: `Conta a pagar · vence ${formatarData(c.vencimento)}`,
        valor: valorVisivel(c.valor)
    });
}

function htmlLimiteEmAlerta(o) {
    return htmlLinhaFeed({
        icone: `<span class="feed-icon feed-icon-neutral" aria-hidden="true">${ICONES.categoria}</span>`,
        titulo: o.categoriaDescricao,
        href: '/orcamento',
        etiquetas: `<span class="badge${o.percentual > 100 ? ' badge-expense' : ''}">${formatarPercentual(o.percentual)} do limite</span>`,
        meta: ocultarValores ? 'Limite do mês' : `Limite do mês: ${formatarMoeda(o.gasto)} de ${formatarMoeda(o.valor)}`
    });
}

function htmlConta(conta) {
    const negativo = !ocultarValores && conta.saldoAtual < 0;
    return `
        <a href="${conta.cartao ? '/contas/fatura' : '/transacoes'}?contaId=${encodeURIComponent(conta.id)}" class="account-tile">
            <div class="account-tile-left">
                <span class="account-tile-icon" aria-hidden="true">${conta.cartao ? ICONES.cartao : conta.cofrinho ? ICONES.cofrinho : ICONES.conta}</span>
                <div class="account-tile-info">
                    <span class="account-tile-name">${escaparHTML(conta.descricao)}</span>
                    <strong class="account-tile-balance num${negativo ? ' negative' : ''}">${escaparHTML(valorVisivel(conta.saldoAtual))}</strong>
                </div>
            </div>
            ${ICONES.seta}
        </a>`;
}

function htmlMovimentacao(t) {
    return htmlLinhaFeed({
        icone: htmlIconeTransacao(t),
        titulo: t.descricao,
        meta: `${formatarData(t.dataTransacao)} · ${t.categoriaDescricao} · ${t.contaDescricao}`,
        valor: ocultarValores ? VALOR_OCULTO : valorComSinal(t.tipo, t.valor),
        classeValor: ocultarValores ? '' : classeDoTipo(t.tipo)
    });
}

function alternarOcultarValores() {
    ocultarValores = !ocultarValores;
    gravarArmazenado(CHAVE_OCULTAR_VALORES, ocultarValores ? '1' : '0');
    atualizarBotaoOcultar();
    renderizarResumo();
}

function atualizarBotaoOcultar() {
    const rotulo = ocultarValores ? 'Mostrar valores' : 'Ocultar valores';
    $('#btnOcultarValores').attr({ 'aria-label': rotulo, title: rotulo });
    $('#btnOcultarValores .icone-olho').oculto(ocultarValores);
    $('#btnOcultarValores .icone-olho-fechado').oculto(!ocultarValores);
}

