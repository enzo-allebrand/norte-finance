// Contas: saldo de cada conta, total e cadastro/edição/exclusão.
let contas = [];
let contaEditandoId = null;
// "conta", "cartao" ou "cofrinho".
let tipoFormulario = 'conta';
let cofrinhoAjustandoId = null;
const sequenciaContas = criarSequenciaBuscas();

$(function () {
    $('#btnNova, #btnPrimeiraConta').on('click', () => abrirFormulario(null));
    $('#modalConta [data-fechar-modal]').on('click', () => fecharModal('#modalConta'));
    $('#tipoConta [data-tipo-conta]').on('click', function () {
        definirTipo(String($(this).data('tipo-conta')));
    });
    $('#trocoMultiplicador').html(Array.from({ length: 10 }, (_, i) => `<option value="${i + 1}">${i + 1}x o troco</option>`).join(''));
    $('#trocoContaId, #trocoMultiplicador').on('change', atualizarDicaTroco);
    $('#modalAjuste [data-fechar-modal]').on('click', () => fecharModal('#modalAjuste'));
    $('#formAjuste').on('submit', function (evento) {
        evento.preventDefault();
        ajustarSaldo();
    });
    $('#listaContas').on('click', '[data-ajustar]', function () {
        abrirAjuste(contas.find(c => c.id === Number($(this).data('ajustar'))));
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

function htmlDetalheCofrinho(c) {
    const rendimento = c.percentualCdi === null
        ? 'Sem rendimento'
        : `${formatarPercentual(c.percentualCdi)} do CDI · <span class="positive num">+${formatarMoeda(c.rendimentoMes)}</span> no mês`;
    const id = encodeURIComponent(c.id);
    return `<span class="muted">${rendimento}</span>
                <span class="cofrinho-acoes">
                    <a href="/transferencia?destino=${id}" class="link-action">Guardar</a>
                    <a href="/transferencia?origem=${id}" class="link-action">Resgatar</a>
                    <button type="button" class="link-action link-botao" data-ajustar="${c.id}">Ajustar</button>
                    <a href="/transacoes?contaId=${id}" class="link-action">Extrato</a>
                </span>`;
}

function htmlConta(c) {
    const detalhe = c.cofrinho ? htmlDetalheCofrinho(c) : c.cartao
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
                    <span class="account-tile-icon" aria-hidden="true">${c.cartao ? ICONES.cartao : c.cofrinho ? ICONES.cofrinho : ICONES.conta}</span>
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

function definirTipo(tipo) {
    tipoFormulario = tipo;
    $('#tipoConta [data-tipo-conta]').each(function () {
        const marcado = $(this).data('tipo-conta') === tipo;
        $(this).toggleClass('active', marcado).attr('aria-checked', String(marcado));
    });
    $('#camposCartao').oculto(tipo !== 'cartao');
    $('#camposCofrinho').oculto(tipo !== 'cofrinho');
    $('#campoSaldoInicial').oculto(tipo === 'cartao');
}

function atualizarDicaTroco() {
    const comTroco = Boolean($('#trocoContaId').val());
    $('#campoMultiplicador').oculto(!comTroco);
    // Mesmo exemplo sempre: faltam 10 centavos para o próximo real.
    $('#dicaTroco').text(comTroco
        ? `Despesa de ${formatarMoeda(29.9)} registrada no app guarda ${formatarMoeda(0.1 * Number($('#trocoMultiplicador').val()))}. Extrato importado não gera troco.`
        : '');
}

function preencherCofrinho(conta) {
    const comuns = contasSemCofrinho(contasSemCartao(contas));
    $('#percentualCdi').val(conta ? conta.percentualCdi ?? '' : 100);
    $('#trocoContaId').html('<option value="">Não guardar troco</option>' + htmlOpcoes(comuns))
        .val(conta && conta.trocoContaId ? String(conta.trocoContaId) : '');
    $('#trocoMultiplicador').val(String((conta && conta.trocoMultiplicador) || 1));
    atualizarDicaTroco();
}

function abrirAjuste(conta) {
    cofrinhoAjustandoId = conta.id;
    limparAlertas('#alertasAjuste');
    $('#tituloModalAjuste').text(`Ajustar ${conta.descricao}`);
    $('#saldoReal').val(Math.max(conta.saldoAtual, 0));
    abrirModal('#modalAjuste');
}

async function ajustarSaldo() {
    const saldo = numeroOuNulo($('#saldoReal').val());
    if (saldo === null) {
        mostrarAlerta('#alertasAjuste', 'error', 'Informe o saldo que o banco mostra.');
        return;
    }
    const id = cofrinhoAjustandoId;
    await salvarNoModal({
        modal: '#modalAjuste',
        alertas: '#alertasAjuste',
        gravar: () => Conta_AjustarCofrinho(id, saldo),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível ajustar o saldo.'
    });
}

function abrirFormulario(conta) {
    // O tipo não muda depois do cadastro.
    $('#tipoConta').oculto(Boolean(conta));
    definirTipo(!conta ? 'conta' : conta.cartao ? 'cartao' : conta.cofrinho ? 'cofrinho' : 'conta');
    preencherCofrinho(conta && conta.cofrinho ? conta : null);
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

    const payload = tipoFormulario === 'cartao'
        ? {
            descricao,
            cartao: true,
            limite: numeroOuNulo($('#limite').val()),
            diaFechamento: numeroOuNulo($('#diaFechamento').val()),
            diaVencimento: numeroOuNulo($('#diaVencimento').val())
        }
        : { descricao, saldoInicial: numeroOuNulo($('#saldoInicial').val()) ?? 0, saldoDesde: $('#saldoDesde').val() || null };
    if (tipoFormulario === 'cofrinho') {
        const trocoContaId = numeroOuNulo($('#trocoContaId').val());
        Object.assign(payload, {
            cofrinho: true,
            percentualCdi: numeroOuNulo($('#percentualCdi').val()),
            trocoContaId,
            trocoMultiplicador: trocoContaId ? Number($('#trocoMultiplicador').val()) : null
        });
    }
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
