// Contas: saldo de cada conta, total e cadastro/edição/exclusão.
let contas = [];
let contaEditandoId = null;
let cadastrandoCartao = false;
const sequenciaContas = criarSequenciaBuscas();

$(function () {
    $('#btnNova, #btnPrimeiraConta').on('click', () => abrirFormulario(null));
    $('#modalConta [data-fechar-modal]').on('click', () => fecharModal('#modalConta'));
    $('#tipoConta [data-cartao]').on('click', function () {
        definirCartao($(this).data('cartao') === 'sim');
    });
    $('#formConta').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });

    $('#listaContas').on('click', '[data-editar]', function () {
        abrirFormulario(contas.find(c => c.id === Number($(this).data('editar'))));
    });
    $('#listaContas').on('click', '[data-excluir]', function () {
        solicitarExclusao(contas.find(c => c.id === Number($(this).data('excluir'))));
    });

    carregarContas();
});

// Duas gravações seguidas: a lista mais antiga não pode chegar por último.
async function carregarContas(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    const busca = sequenciaContas.proxima();
    try {
        const lista = await Conta_Listar();
        if (!sequenciaContas.ehUltima(busca)) {
            return;
        }
        contas = lista;
        renderizar();
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function renderizar() {
    const vazio = contas.length === 0;
    // Cartão é dívida: não entra no total disponível.
    const total = contasSemCartao(contas).reduce((soma, c) => soma + Number(c.saldoAtual), 0);

    $('#vazio').oculto(!vazio);
    $('#totalContas').oculto(vazio);
    $('#totalContasValor').text(formatarMoeda(total)).toggleClass('negative', total < 0);
    $('#listaContas').oculto(vazio).html(contas.map(htmlConta).join(''));
}

function htmlConta(c) {
    const detalhe = c.cartao
        ? `<span class="muted">${c.limite === null ? `Fecha dia ${c.diaFechamento}, vence dia ${c.diaVencimento}` : `Disponível: ${formatarMoeda(c.limiteDisponivel)}`}</span>
                <a href="/contas/fatura?contaId=${encodeURIComponent(c.id)}" class="link-action">Fatura</a>`
        : `<span class="account-mini-flow num">
                    <span class="positive">+${formatarMoeda(c.totalReceitas)}</span>
                    <span>·</span>
                    <span class="negative">-${formatarMoeda(c.totalDespesas)}</span>
                </span>
                <a href="/transacoes?contaId=${encodeURIComponent(c.id)}" class="link-action">Extrato</a>`;

    return `
        <article class="card account-manage-card">
            <div class="account-manage-head">
                <div class="account-manage-title">
                    <span class="account-tile-icon" aria-hidden="true">${c.cartao ? ICONES.cartao : ICONES.conta}</span>
                    <h2>${escaparHTML(c.descricao)}</h2>
                </div>
                <div class="row-actions">
                    ${htmlBotaoEditar(c.id, 'conta')}
                    ${htmlBotaoExcluir(c.id, 'conta')}
                </div>
            </div>

            <strong class="account-manage-balance num${c.saldoAtual < 0 ? ' negative' : ''}">${formatarMoeda(c.saldoAtual)}</strong>

            <div class="account-manage-footer">
                ${detalhe}
            </div>
        </article>`;
}

function definirCartao(cartao) {
    cadastrandoCartao = cartao;
    $('#tipoConta [data-cartao]').each(function () {
        const marcado = ($(this).data('cartao') === 'sim') === cartao;
        $(this).toggleClass('active', marcado).attr('aria-checked', String(marcado));
    });
    $('#camposCartao').oculto(!cartao);
    $('#campoSaldoInicial').oculto(cartao);
}

function abrirFormulario(conta) {
    // O tipo não muda depois do cadastro.
    $('#tipoConta').oculto(Boolean(conta));
    definirCartao(Boolean(conta && conta.cartao));
    $('#limite').val(conta && conta.limite !== null ? conta.limite : '');
    $('#diaFechamento').val(conta ? conta.diaFechamento : '');
    $('#diaVencimento').val(conta ? conta.diaVencimento : '');
    contaEditandoId = conta ? conta.id : null;
    limparAlertas('#alertasModal');
    $('#tituloModalConta').text(conta ? 'Editar conta' : 'Nova conta');
    $('#btnSalvar').text(conta ? 'Salvar' : 'Cadastrar');
    $('#descricao').val(conta ? conta.descricao : '');
    $('#saldoInicial').val(conta ? conta.saldoInicial : 0);
    $('#saldoDesde').val(conta ? conta.saldoDesde || '' : hojeIso());
    abrirModal('#modalConta');
}

async function salvar() {
    const descricao = $('#descricao').val().trim();
    if (!descricao) {
        mostrarAlerta('#alertasModal', 'error', 'Informe o nome da conta.');
        return;
    }

    const payload = cadastrandoCartao
        ? {
            descricao,
            cartao: true,
            limite: numeroOuNulo($('#limite').val()),
            diaFechamento: numeroOuNulo($('#diaFechamento').val()),
            diaVencimento: numeroOuNulo($('#diaVencimento').val())
        }
        : { descricao, saldoInicial: numeroOuNulo($('#saldoInicial').val()) ?? 0, saldoDesde: $('#saldoDesde').val() || null };
    const id = contaEditandoId;
    await salvarNoModal({
        modal: '#modalConta',
        gravar: () => id ? Conta_Alterar(id, payload) : Conta_Incluir(payload),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível salvar a conta.'
    });
}

function solicitarExclusao(conta) {
    if (!conta) {
        return;
    }

    confirmarExclusao({
        titulo: 'Excluir conta',
        mensagem: `Deseja excluir a conta "${conta.descricao}"? Contas que possuem lançamentos vinculados não podem ser removidas.`,
        excluir: () => Conta_Excluir(conta.id),
        aoExcluir: concluirAlteracao,
        erro: 'Não foi possível excluir a conta.'
    });
}

async function concluirAlteracao(retorno) {
    mostrarAlerta('#alertas', 'success', retorno.message);
    await carregarContas(true);
}
