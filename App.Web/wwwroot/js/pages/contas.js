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
                    <button type="button" class="row-icon-btn" data-editar="${c.id}" title="Editar conta" aria-label="Editar conta">${ICONES.editar}</button>
                    <button type="button" class="row-icon-btn row-icon-btn-danger" data-excluir="${c.id}" title="Excluir conta" aria-label="Excluir conta">${ICONES.excluir}</button>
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
    const $botao = $('#btnSalvar');

    limparAlertas('#alertasModal');
    definirModalOcupado('#modalConta', true);
    definirBotaoCarregando($botao, true, 'Salvando...');

    try {
        const retorno = id ? await Conta_Alterar(id, payload) : await Conta_Incluir(payload);
        definirModalOcupado('#modalConta', false);
        fecharModal('#modalConta');
        mostrarAlerta('#alertas', 'success', retorno.message || 'Conta salva com sucesso.');
        await carregarContas(true);
    } catch (erro) {
        mostrarErroApi('#alertasModal', erro, 'Não foi possível salvar a conta.');
    } finally {
        definirModalOcupado('#modalConta', false);
        definirBotaoCarregando($botao, false);
    }
}

function solicitarExclusao(conta) {
    if (!conta) {
        return;
    }

    confirmarAcao({
        titulo: 'Excluir conta',
        mensagem: `Deseja excluir a conta "${conta.descricao}"? Contas que possuem lançamentos vinculados não podem ser removidas.`,
        textoConfirmar: 'Excluir',
        aoConfirmar: async () => {
            try {
                const retorno = await Conta_Excluir(conta.id);
                mostrarAlerta('#alertas', 'success', retorno.message || 'Conta excluída com sucesso.');
                await carregarContas(true);
            } catch (erro) {
                mostrarErroApi('#alertas', erro, 'Não foi possível excluir a conta.');
            }
        }
    });
}
