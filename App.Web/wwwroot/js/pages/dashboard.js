// Tela inicial: saldo total, entradas/saídas, contas e últimas movimentações.
const CHAVE_OCULTAR_VALORES = 'norte_hide_values';

let resumoAtual = null;
let ocultarValores = lerPreferenciaOcultar();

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
    return ocultarValores ? 'R$ •••••' : formatarMoeda(valor);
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

    $('#semContas').oculto(r.contas.length > 0);
    $('#listaContas').oculto(r.contas.length === 0).html(r.contas.map(htmlConta).join(''));

    $('#semMovimentacoes').oculto(r.ultimasTransacoes.length > 0);
    $('#listaUltimas').oculto(r.ultimasTransacoes.length === 0).html(r.ultimasTransacoes.map(htmlMovimentacao).join(''));
}

function htmlConta(conta) {
    const negativo = !ocultarValores && conta.saldoAtual < 0;
    return `
        <a href="/transacoes?contaId=${encodeURIComponent(conta.id)}" class="account-tile">
            <div class="account-tile-left">
                <span class="account-tile-icon" aria-hidden="true">${ICONES.conta}</span>
                <div class="account-tile-info">
                    <span class="account-tile-name">${escaparHTML(conta.descricao)}</span>
                    <strong class="account-tile-balance num${negativo ? ' negative' : ''}">${escaparHTML(valorVisivel(conta.saldoAtual))}</strong>
                </div>
            </div>
            ${ICONES.seta}
        </a>`;
}

function htmlMovimentacao(t) {
    const receita = t.tipo === 'R';
    const classeValor = ocultarValores ? '' : (receita ? ' positive' : ' negative');
    const valor = ocultarValores ? 'R$ •••••' : `${receita ? '+' : '-'} ${formatarMoeda(t.valor)}`;

    return `
        <div class="feed-row">
            <div class="feed-left">
                ${htmlIconeTransacao(t)}
                <div class="feed-body">
                    <div class="feed-title-line">
                        <span class="feed-title">${escaparHTML(t.descricao)}</span>
                    </div>
                    <span class="feed-meta">${escaparHTML(t.categoriaDescricao)} · ${escaparHTML(t.contaDescricao)} · ${formatarDiaMes(t.dataTransacao)}</span>
                </div>
            </div>
            <div class="feed-right">
                <span class="feed-amount num${classeValor}">${escaparHTML(valor)}</span>
            </div>
        </div>`;
}

function alternarOcultarValores() {
    ocultarValores = !ocultarValores;
    try {
        localStorage.setItem(CHAVE_OCULTAR_VALORES, ocultarValores ? '1' : '0');
    } catch (e) { /* armazenamento bloqueado */ }
    atualizarBotaoOcultar();
    renderizarResumo();
}

function atualizarBotaoOcultar() {
    const rotulo = ocultarValores ? 'Mostrar valores' : 'Ocultar valores';
    $('#btnOcultarValores').attr({ 'aria-label': rotulo, title: rotulo });
    $('#btnOcultarValores .icone-olho').oculto(ocultarValores);
    $('#btnOcultarValores .icone-olho-fechado').oculto(!ocultarValores);
}

function lerPreferenciaOcultar() {
    try {
        return localStorage.getItem(CHAVE_OCULTAR_VALORES) === '1';
    } catch (e) {
        return false;
    }
}
