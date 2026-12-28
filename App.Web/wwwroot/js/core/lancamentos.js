// Lançamentos: linha da lista, formulário (modal _ModalLancamento.cshtml) e exclusão. Compartilhado pelo extrato e
// pela agenda; a página decide o que recarregar depois.
const formLancamento = {
    categorias: [],
    editandoId: null,
    tipo: 'D',
    aoSalvar: null
};

// aoSalvar(retorno): async, depois de gravar. aoFechar(): opcional, sempre que o modal fecha.
function configurarFormLancamento({ aoSalvar, aoFechar }) {
    formLancamento.aoSalvar = aoSalvar;

    $('#modalLancamento [data-tipo]').on('click', function () {
        alterarTipoLancamento(String($(this).data('tipo')));
    });
    $('#modalLancamento [data-fechar-modal]').on('click', () => fecharModal('#modalLancamento'));
    $('#modalLancamento').on('modal:fechado', () => {
        formLancamento.editandoId = null;
        if (aoFechar) {
            aoFechar();
        }
    });
    $('#formLancamento').on('submit', function (evento) {
        evento.preventDefault();
        salvarLancamento();
    });
}

/* ===== Linha da lista ===== */

// quando: data/hora já formatada (o extrato mostra a data; a agenda, só a hora).
function htmlLinhaLancamento(t, quando) {
    const editando = formLancamento.editandoId === t.id && !$('#modalLancamento').prop('hidden');

    return htmlLinhaFeed({
        classe: editando ? 'feed-row-editing' : '',
        icone: htmlIconeTransacao(t),
        titulo: t.descricao,
        etiquetas: (t.transferenciaId ? '<span class="badge badge-transfer">Transferência</span>' : '')
            + (t.lancamentoFixoId ? '<span class="badge badge-fixo" title="Gerado por um lançamento fixo">Fixo</span>' : ''),
        meta: `${t.categoriaDescricao} · ${t.contaDescricao} · ${quando}`,
        valor: valorComSinal(t.tipo, t.valor),
        classeValor: classeDoTipo(t.tipo),
        // Transferência não pode ser editada.
        acoes: (t.transferenciaId ? '' : htmlBotaoEditar(t.id, 'lançamento')) + htmlBotaoExcluir(t.id, 'lançamento')
    });
}

/* ===== Formulário ===== */

function alterarTipoLancamento(tipo, categoriaPreferida) {
    formLancamento.tipo = tipo;
    marcarTipoNoModal('#modalLancamento', tipo);
    preencherCategoriasDoTipo('#modalLancamento', formLancamento.categorias, tipo, categoriaPreferida);
}

// transacao null = novo; iniciais (só no novo): { contaId, categoriaId, data ("aaaa-mm-dd") }.
function abrirFormLancamento(transacao, contas, categorias, iniciais = {}) {
    formLancamento.categorias = categorias;
    formLancamento.editandoId = transacao ? transacao.id : null;

    limparAlertas('#alertasModal');
    const semContas = contas.length === 0;
    $('#avisoSemContas').oculto(!semContas);
    $('#formLancamento').oculto(semContas);
    $('#tituloModalLancamento').text(transacao ? 'Editar lançamento' : 'Novo lançamento');
    $('#btnSalvar').text(transacao ? 'Salvar' : 'Registrar');

    $('#contaId').html(htmlOpcoesContasComSaldo(contas));
    const contaId = transacao ? transacao.contaId : (iniciais.contaId || (contas[0] && contas[0].id));
    if (contaId) {
        $('#contaId').val(String(contaId));
    }

    const agora = agoraParaInput();
    $('#valor').val(transacao ? transacao.valor : '');
    $('#descricao').val(transacao ? transacao.descricao : '');
    $('#dataTransacao').val(transacao
        ? String(transacao.dataTransacao).slice(0, 16)
        : (iniciais.data ? iniciais.data + agora.slice(10) : agora));

    $('#categoriaId').empty();
    alterarTipoLancamento(transacao ? transacao.tipo : 'D', transacao ? transacao.categoriaId : iniciais.categoriaId);
    abrirModal('#modalLancamento');
}

async function salvarLancamento() {
    const descricao = $('#descricao').val().trim();
    const valor = numeroOuNulo($('#valor').val());
    const contaId = numeroOuNulo($('#contaId').val());
    const categoriaId = numeroOuNulo($('#categoriaId').val());

    if (!descricao) {
        mostrarAlerta('#alertasModal', 'error', 'Informe a descrição do lançamento.');
        return;
    }
    if (!contaId || !categoriaId || !valor || valor <= 0) {
        mostrarAlerta('#alertasModal', 'error', 'Preencha conta, categoria e um valor maior que zero.');
        return;
    }

    const payload = {
        descricao,
        valor,
        tipo: formLancamento.tipo,
        dataTransacao: dataHoraInputParaApi($('#dataTransacao').val()),
        contaId,
        categoriaId
    };

    const id = formLancamento.editandoId;
    await salvarNoModal({
        modal: '#modalLancamento',
        gravar: () => id ? Transacao_Alterar(id, payload) : Transacao_Incluir(payload),
        aoSalvar: formLancamento.aoSalvar,
        erro: id ? 'Não foi possível atualizar o lançamento.' : 'Não foi possível registrar o lançamento.'
    });
}

/* ===== Exclusão ===== */

function confirmarExclusaoLancamento(t, aoExcluir) {
    const mensagem = t.transferenciaId
        ? `O lançamento "${t.descricao}" faz parte de uma transferência entre contas. Ao excluir, tanto a saída quanto a entrada correspondentes serão removidas.`
        : `Tem certeza que deseja excluir o lançamento "${t.descricao}" no valor de ${formatarMoeda(t.valor)}? Esta ação não pode ser desfeita.`;

    confirmarExclusao({
        titulo: 'Excluir lançamento',
        mensagem,
        excluir: () => Transacao_Excluir(t.id),
        aoExcluir,
        erro: 'Não foi possível excluir o lançamento.'
    });
}
