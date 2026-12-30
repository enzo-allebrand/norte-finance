// Contas a pagar: pendentes, pagas recentes, cadastro e pagamento (que vira lançamento no extrato).
const estadoContas = { itens: [], contas: [], categorias: [], editandoId: null, pagandoId: null };
const sequenciaContasPagar = criarSequenciaBuscas();

$(function () {
    $('#btnNova').on('click', () => abrirFormulario(null));
    $('#modalConta, #modalPagar').on('click', '[data-fechar-modal]', function () {
        fecharModal($(this).closest('.modal-backdrop'));
    });
    $('#formConta').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });
    $('#formPagar').on('submit', function (evento) {
        evento.preventDefault();
        pagar();
    });

    const aoClicar = (atributo, acao) => $('#conteudoContas').on('click', `[data-${atributo}]`, function () {
        const conta = estadoContas.itens.find(c => c.id === Number($(this).data(atributo)));
        if (conta) {
            acao(conta);
        }
    });
    aoClicar('pagar', abrirPagamento);
    aoClicar('editar', abrirFormulario);
    aoClicar('excluir', solicitarExclusao);

    carregar();
});

// Duas gravações seguidas: a lista mais antiga não pode chegar por último.
async function carregar() {
    const busca = sequenciaContasPagar.proxima();
    try {
        const [itens, contas, categorias] = await Promise.all([ContaPagar_Listar(), Conta_Listar(), Categoria_Listar()]);
        if (!sequenciaContasPagar.ehUltima(busca)) {
            return;
        }
        Object.assign(estadoContas, { itens, contas: contasSemCofrinho(contas), categorias });
        $('#btnNova').prop('disabled', false);
        renderizar();
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar as contas a pagar.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function renderizar() {
    const pendentes = estadoContas.itens.filter(c => !c.paga);
    const pagas = estadoContas.itens.filter(c => c.paga);

    $('#totalPendente').oculto(pendentes.length === 0);
    $('#totalPendenteValor').text(formatarMoeda(pendentes.reduce((soma, c) => soma + Number(c.valor), 0)));
    $('#semPendentes').oculto(pendentes.length > 0);
    $('#listaPendentes').html(pendentes.map(htmlContaPagar).join(''));
    $('#blocoPagas').oculto(pagas.length === 0);
    $('#listaPagas').html(pagas.map(htmlContaPagar).join(''));
    $('#conteudoContas').oculto(false);
}

function htmlContaPagar(c) {
    return htmlLinhaFeed({
        classe: 'feed-row-quebra',
        icone: htmlIconeTransacao({ tipo: 'D' }),
        titulo: c.descricao,
        etiquetas: (c.paga ? '<span class="badge badge-income">Paga</span>' : htmlEtiquetaVencimento(c))
            + (c.mensal ? '<span class="badge badge-fixo">Mensal</span>' : ''),
        meta: `${c.categoriaDescricao} · vence ${formatarData(c.vencimento)}`,
        valor: formatarMoeda(c.valor),
        acoes: c.paga ? '' : `<button type="button" class="btn btn-soft btn-small" data-pagar="${c.id}">Pagar</button>`
            + htmlBotaoEditar(c.id, 'conta a pagar') + htmlBotaoExcluir(c.id, 'conta a pagar')
    });
}

/* ===== Cadastro ===== */

function abrirFormulario(conta) {
    estadoContas.editandoId = conta ? conta.id : null;
    limparAlertas('#alertasModal');
    $('#tituloModalConta').text(conta ? 'Editar conta a pagar' : 'Nova conta a pagar');
    $('#descricao').val(conta ? conta.descricao : '');
    $('#valor').val(conta ? conta.valor : '');
    $('#vencimento').val(conta ? conta.vencimento : hojeIso());
    $('#mensal').prop('checked', Boolean(conta && conta.mensal));
    preencherCategoriasDoTipo('#modalConta', estadoContas.categorias, 'D', conta && conta.categoriaId);
    abrirModal('#modalConta');
}

async function salvar() {
    const payload = {
        descricao: $('#descricao').val().trim(),
        valor: numeroOuNulo($('#valor').val()),
        vencimento: $('#vencimento').val() || null,
        categoriaId: numeroOuNulo($('#categoriaId').val()),
        mensal: $('#mensal').is(':checked')
    };
    if (!payload.descricao || !payload.valor || payload.valor <= 0 || !payload.vencimento) {
        mostrarAlerta('#alertasModal', 'error', 'Preencha descrição, valor e vencimento.');
        return;
    }

    const id = estadoContas.editandoId;
    await salvarNoModal({
        modal: '#modalConta',
        gravar: () => id ? ContaPagar_Alterar(id, payload) : ContaPagar_Incluir(payload),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível salvar a conta a pagar.'
    });
}

function solicitarExclusao(conta) {
    confirmarExclusao({
        titulo: 'Excluir conta a pagar',
        mensagem: conta.mensal
            ? `Deseja excluir "${conta.descricao}"? As dos próximos meses deixam de ser criadas.`
            : `Deseja excluir "${conta.descricao}"?`,
        excluir: () => ContaPagar_Excluir(conta.id),
        aoExcluir: concluirAlteracao,
        erro: 'Não foi possível excluir a conta a pagar.'
    });
}

/* ===== Pagamento ===== */

function abrirPagamento(conta) {
    if (estadoContas.contas.length === 0) {
        mostrarAlerta('#alertas', 'warning', 'Cadastre uma conta antes de registrar o pagamento.');
        return;
    }
    estadoContas.pagandoId = conta.id;
    limparAlertas('#alertasPagar');
    $('#tituloModalPagar').text(`Pagar ${conta.descricao}`);
    $('#valorPago').val(conta.valor);
    $('#dataPagamento').val(hojeIso());
    const escolhida = $('#contaPagamento').val();
    $('#contaPagamento').html(htmlOpcoesContasComSaldo(estadoContas.contas));
    if (escolhida) {
        $('#contaPagamento').val(escolhida);
    }
    abrirModal('#modalPagar');
}

async function pagar() {
    await salvarNoModal({
        modal: '#modalPagar',
        alertas: '#alertasPagar',
        gravar: () => ContaPagar_Pagar(estadoContas.pagandoId, {
            contaId: numeroOuNulo($('#contaPagamento').val()),
            valor: numeroOuNulo($('#valorPago').val()),
            data: $('#dataPagamento').val() || null
        }),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível registrar o pagamento.'
    });
}

async function concluirAlteracao(retorno) {
    mostrarAlerta('#alertas', 'success', retorno.message);
    await carregar();
}
