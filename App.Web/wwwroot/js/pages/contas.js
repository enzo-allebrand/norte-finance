// Contas: saldo de cada conta, total e cadastro/edição/exclusão.
let contas = [];
let contaEditandoId = null;

$(function () {
    $('#btnNova, #btnPrimeiraConta').on('click', () => abrirFormulario(null));
    $('#modalConta [data-fechar-modal]').on('click', () => fecharModal('#modalConta'));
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

async function carregarContas(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    try {
        contas = await Conta_Listar();
        renderizar();
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function renderizar() {
    const vazio = contas.length === 0;
    const total = contas.reduce((soma, c) => soma + Number(c.saldoAtual), 0);

    $('#vazio').oculto(!vazio);
    $('#totalContas').oculto(vazio);
    $('#totalContasValor').text(formatarMoeda(total)).toggleClass('negative', total < 0);
    $('#listaContas').oculto(vazio).html(contas.map(htmlConta).join(''));
}

function htmlConta(c) {
    return `
        <article class="card account-manage-card">
            <div class="account-manage-head">
                <div class="account-manage-title">
                    <span class="account-tile-icon" aria-hidden="true">${ICONES.conta}</span>
                    <h2>${escaparHTML(c.descricao)}</h2>
                </div>
                <div class="row-actions">
                    ${htmlBotaoEditar(c.id, 'conta')}
                    ${htmlBotaoExcluir(c.id, 'conta')}
                </div>
            </div>

            <strong class="account-manage-balance num${c.saldoAtual < 0 ? ' negative' : ''}">${formatarMoeda(c.saldoAtual)}</strong>

            <div class="account-manage-footer">
                <span class="account-mini-flow num">
                    <span class="positive">+${formatarMoeda(c.totalReceitas)}</span>
                    <span>·</span>
                    <span class="negative">-${formatarMoeda(c.totalDespesas)}</span>
                </span>
                <a href="/transacoes?contaId=${encodeURIComponent(c.id)}" class="link-action">Extrato</a>
            </div>
        </article>`;
}

function abrirFormulario(conta) {
    contaEditandoId = conta ? conta.id : null;
    limparAlertas('#alertasModal');
    $('#tituloModalConta').text(conta ? 'Editar conta' : 'Nova conta');
    $('#btnSalvar').text(conta ? 'Salvar' : 'Cadastrar');
    $('#descricao').val(conta ? conta.descricao : '');
    $('#saldoInicial').val(conta ? conta.saldoInicial : 0);
    abrirModal('#modalConta');
}

async function salvar() {
    const descricao = $('#descricao').val().trim();
    if (!descricao) {
        mostrarAlerta('#alertasModal', 'error', 'Informe o nome da conta.');
        return;
    }

    const payload = { descricao, saldoInicial: numeroOuNulo($('#saldoInicial').val()) ?? 0 };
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
