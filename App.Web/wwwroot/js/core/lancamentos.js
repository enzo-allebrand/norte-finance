// Lançamentos: linha da lista, formulário (modal _ModalLancamento.cshtml) e exclusão. Compartilhado pelo extrato e
// pela agenda; a página decide o que recarregar depois.
const formLancamento = {
    contas: [],
    categorias: [],
    editandoId: null,
    // O lançamento em edição (para "Repetir hoje").
    original: null,
    tipo: 'D',
    aoSalvar: null,
    // null = buscar de novo na próxima abertura.
    sugestoes: null,
    // Escolhidos pelo usuário: a sugestão não troca.
    contaEscolhida: false,
    categoriaEscolhida: false,
    // "Salvar e adicionar outro": quantos já foram gravados com o modal aberto.
    registrados: 0,
    // Fora da tela: mantém a ordem do dia no extrato.
    hora: ''
};

// aoSalvar(retorno): async, depois de gravar (vários em sequência = uma vez só, ao fechar).
// aoFechar(): opcional, sempre que o modal fecha.
function configurarFormLancamento({ aoSalvar, aoFechar }) {
    formLancamento.aoSalvar = aoSalvar;

    $('#modalLancamento [data-tipo]').on('click', function () {
        alterarTipoLancamento(String($(this).data('tipo')));
    });
    $('#contaId').on('change', () => {
        formLancamento.contaEscolhida = true;
        atualizarParcelas();
    });
    $('#categoriaId').on('change', () => { formLancamento.categoriaEscolhida = true; });
    $('#valor, #parcelas').on('input', atualizarParcelas);
    $('#dataTransacao').on('change', atualizarAvisoSaldo);
    $('#descricao').on('input', aplicarSugestao);
    $('#btnSalvarOutro').on('click', () => salvarLancamento(true));
    $('#btnRepetir').on('click', () => {
        const original = formLancamento.original;
        fecharModal('#modalLancamento');
        repetirLancamento(original, formLancamento.contas, formLancamento.categorias);
    });
    // Depois do primeiro "adicionar outro", Enter repete a ação em vez de fechar o formulário.
    $('#formLancamento').on('keydown', 'input', function (evento) {
        if (evento.key === 'Enter' && formLancamento.registrados > 0) {
            evento.preventDefault();
            salvarLancamento(true);
        }
    });

    $('#modalLancamento [data-fechar-modal]').on('click', () => fecharModal('#modalLancamento'));
    $('#modalLancamento').on('modal:fechado', () => {
        formLancamento.editandoId = null;
        if (aoFechar) {
            aoFechar();
        }
        if (formLancamento.registrados > 0) {
            const quantidade = formLancamento.registrados;
            formLancamento.registrados = 0;
            formLancamento.aoSalvar({ message: quantidade === 1 ? '1 lançamento registrado.' : `${quantidade} lançamentos registrados.` });
        }
    });
    $('#formLancamento').on('submit', function (evento) {
        evento.preventDefault();
        salvarLancamento(false);
    });
}

/* ===== Linha da lista ===== */

function htmlEtiquetaParcela(t) {
    return t.parcela ? `<span class="badge" title="Parcela">${t.parcela}/${t.totalParcelas}</span>` : '';
}

// Parcela fica de fora: o valor dela não é o da compra.
function podeRepetir(t) {
    return !t.transferenciaId && !t.parcela;
}

// No celular não cabe na linha: lá o "Repetir hoje" fica no formulário de edição.
function htmlBotaoRepetir(id) {
    return `<button type="button" class="row-icon-btn botao-repetir" data-repetir="${id}" title="Repetir hoje" aria-label="Repetir lançamento hoje">${ICONES.repetir}</button>`;
}

// Transferência tem tela própria: muda as duas pontas.
function htmlLinkEditarTransferencia(transferenciaId) {
    return `<a href="/transferencia?id=${encodeURIComponent(transferenciaId)}" class="row-icon-btn" title="Editar transferência" aria-label="Editar transferência">${ICONES.editar}</a>`;
}

// quando: data já formatada (a agenda não passa: o dia está no título).
function htmlLinhaLancamento(t, quando) {
    const editando = formLancamento.editandoId === t.id && !$('#modalLancamento').prop('hidden');

    return htmlLinhaFeed({
        classe: editando ? 'feed-row-editing' : '',
        icone: htmlIconeTransacao(t),
        titulo: t.descricao,
        etiquetas: (t.transferenciaId ? '<span class="badge badge-transfer">Transferência</span>' : '')
            + (t.lancamentoFixoId ? '<span class="badge badge-fixo" title="Gerado por um lançamento fixo">Fixo</span>' : '')
            + htmlEtiquetaParcela(t),
        meta: [quando, t.categoriaDescricao, t.contaDescricao].filter(Boolean).join(' · '),
        valor: valorComSinal(t.tipo, t.valor),
        classeValor: classeDoTipo(t.tipo),
        acoes: (podeRepetir(t) ? htmlBotaoRepetir(t.id) : '')
            + (t.transferenciaId ? htmlLinkEditarTransferencia(t.transferenciaId) : htmlBotaoEditar(t.id, 'lançamento'))
            + htmlBotaoExcluir(t.id, 'lançamento')
    });
}

/* ===== Formulário ===== */

function alterarTipoLancamento(tipo, categoriaPreferida) {
    formLancamento.tipo = tipo;
    marcarTipoNoModal('#modalLancamento', tipo);
    const compativeis = preencherCategoriasDoTipo('#modalLancamento', formLancamento.categorias, tipo, categoriaPreferida);
    $('#btnSalvarOutro').prop('disabled', compativeis.length === 0);
    atualizarParcelas();
}

function contaDoLancamento() {
    return formLancamento.contas.find(c => String(c.id) === $('#contaId').val());
}

function atualizarAvisoSaldo() {
    const texto = textoAntesDoSaldo(contaDoLancamento(), $('#dataTransacao').val());
    $('#avisoSaldo').text(texto).oculto(!texto);
}

// Parcelas só em despesa nova no cartão.
function atualizarParcelas() {
    const conta = contaDoLancamento();
    atualizarAvisoSaldo();
    const permite = Boolean(conta && conta.cartao) && formLancamento.tipo === 'D' && !formLancamento.editandoId;
    $('#campoParcelas').oculto(!permite);

    const parcelas = numeroOuNulo($('#parcelas').val()) || 1;
    const valor = numeroOuNulo($('#valor').val()) || 0;
    $('#dicaParcelas').text(parcelas > 1 && valor > 0
        ? `${parcelas}x de ${formatarMoeda(valor / parcelas)}`
        : 'O valor é o total da compra');
}

// Abre um lançamento novo com os dados de outro e a data de hoje.
function repetirLancamento(t, contas, categorias) {
    const { tipo, valor, descricao, contaId, categoriaId } = t;
    abrirFormLancamento(null, contas, categorias, { tipo, valor, descricao, contaId, categoriaId });
}

// transacao null = novo; iniciais (só no novo): { contaId, categoriaId, data ("aaaa-mm-dd"), tipo, valor, descricao,
// semGastos: { texto, aoClicar } (botão que fecha o formulário sem lançar nada) }.
function abrirFormLancamento(transacao, contas, categorias, iniciais = {}) {
    // O rendimento do cofrinho pode ser corrigido, sem mudar de conta.
    contas = contas.filter(c => !c.cofrinho || (transacao && c.id === transacao.contaId));
    formLancamento.contas = contas;
    formLancamento.categorias = categorias;
    formLancamento.editandoId = transacao ? transacao.id : null;
    formLancamento.original = transacao;
    formLancamento.registrados = 0;
    formLancamento.contaEscolhida = Boolean(transacao || iniciais.contaId);
    formLancamento.categoriaEscolhida = Boolean(transacao || iniciais.categoriaId);

    limparAlertas('#alertasModal');
    const semContas = contas.length === 0;
    $('#avisoSemContas').oculto(!semContas);
    $('#formLancamento').oculto(semContas);
    $('#tituloModalLancamento').text(transacao ? 'Editar lançamento' : 'Novo lançamento');
    $('#btnSalvar').text(transacao ? 'Salvar' : 'Registrar');
    $('#btnSalvarOutro').oculto(Boolean(transacao));
    $('#btnRepetir').oculto(!transacao || !podeRepetir(transacao));
    const semGastos = !transacao && iniciais.semGastos;
    $('#btnModalSemGastos').oculto(!semGastos).text(semGastos ? semGastos.texto : '').off('click').on('click', () => {
        fecharModal('#modalLancamento');
        semGastos.aoClicar();
    });

    $('#contaId').html(htmlOpcoesContasComSaldo(contas));
    const inicial = contas.find(c => String(c.id) === String(iniciais.contaId)) || contas[0];
    const contaId = transacao ? transacao.contaId : inicial && inicial.id;
    if (contaId) {
        $('#contaId').val(String(contaId));
    }

    const quando = transacao ? String(transacao.dataTransacao) : agoraParaInput();
    $('#valor').val(transacao ? transacao.valor : iniciais.valor ?? '');
    $('#descricao').val(transacao ? transacao.descricao : iniciais.descricao || '');
    $('#dataTransacao').val((!transacao && iniciais.data) || quando.slice(0, 10));
    formLancamento.hora = quando.slice(11, 16);
    $('#parcelas').val(1);

    $('#categoriaId').empty();
    alterarTipoLancamento(transacao ? transacao.tipo : iniciais.tipo || 'D', transacao ? transacao.categoriaId : iniciais.categoriaId);
    abrirModal('#modalLancamento');
    if (!transacao) {
        $('#valor').trigger('focus');
        carregarSugestoes();
    }
}

async function carregarSugestoes() {
    if (formLancamento.sugestoes) {
        return;
    }
    try {
        formLancamento.sugestoes = await Transacao_Sugestoes();
        const descricoes = [...new Set(formLancamento.sugestoes.map(s => s.descricao))];
        $('#sugestoesDescricao').html(descricoes.map(d => `<option value="${escaparHTML(d)}"></option>`).join(''));
    } catch (e) {
        // Sem sugestões, o formulário funciona do mesmo jeito.
    }
}

// Descrição igual a uma já usada: repete a categoria e a conta da última vez.
function aplicarSugestao() {
    const texto = $('#descricao').val().trim().toLowerCase();
    if (!texto || formLancamento.editandoId || !formLancamento.sugestoes) {
        return;
    }

    // Só do tipo escolhido: a descrição nunca troca Receita por Despesa.
    const sugestao = formLancamento.sugestoes.find(s => s.tipo === formLancamento.tipo && s.descricao.toLowerCase() === texto);
    if (!sugestao) {
        return;
    }

    if (!formLancamento.categoriaEscolhida) {
        alterarTipoLancamento(sugestao.tipo, sugestao.categoriaId);
    }
    if (!formLancamento.contaEscolhida && formLancamento.contas.some(c => c.id === sugestao.contaId)) {
        $('#contaId').val(String(sugestao.contaId));
        atualizarParcelas();
    }
}

async function salvarLancamento(adicionarOutro) {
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
        dataTransacao: dataHoraParaApi($('#dataTransacao').val(), formLancamento.hora),
        contaId,
        categoriaId,
        parcelas: $('#campoParcelas').prop('hidden') ? null : numeroOuNulo($('#parcelas').val())
    };

    const id = formLancamento.editandoId;
    await salvarNoModal({
        modal: '#modalLancamento',
        manterAberto: adicionarOutro,
        botao: adicionarOutro ? '#btnSalvarOutro' : '[type="submit"]',
        gravar: async () => {
            const retorno = await (id ? Transacao_Alterar(id, payload) : Transacao_Incluir(payload));
            formLancamento.sugestoes = null;
            formLancamento.registrados++;
            if (!adicionarOutro) {
                // Quem fecha agora é este: o total dos anteriores vai na mensagem dele.
                if (formLancamento.registrados > 1) {
                    retorno.message = `${formLancamento.registrados} lançamentos registrados.`;
                }
                formLancamento.registrados = 0;
            }
            return retorno;
        },
        aoSalvar: adicionarOutro ? prepararProximoLancamento : formLancamento.aoSalvar,
        erro: id ? 'Não foi possível atualizar o lançamento.' : 'Não foi possível registrar o lançamento.'
    });
}

// Mantém dia, conta e categoria; limpa o que muda de um gasto para o outro.
function prepararProximoLancamento() {
    const total = formLancamento.registrados;
    mostrarAlerta('#alertasModal', 'success', total === 1 ? 'Lançamento registrado. Pode digitar o próximo.' : `${total} lançamentos registrados. Pode digitar o próximo.`);
    $('#valor, #descricao').val('');
    $('#btnModalSemGastos').oculto(true);
    $('#parcelas').val(1);
    formLancamento.contaEscolhida = true;
    formLancamento.categoriaEscolhida = false;
    atualizarParcelas();
    carregarSugestoes();
    $('#valor').trigger('focus');
}

/* ===== Exclusão ===== */

// recarregar(retorno): async, depois de excluir (retorno sem mensagem: quem avisa é o "Desfazer") e de desfazer.
function confirmarExclusaoLancamento(t, recarregar) {
    let mensagem = `Tem certeza que deseja excluir o lançamento "${t.descricao}" no valor de ${formatarMoeda(t.valor)}?${t.temTroco ? ' O troco guardado no cofrinho volta para a conta.' : ''}`;
    if (t.transferenciaId) {
        mensagem = `O lançamento "${t.descricao}" faz parte de uma transferência entre contas. Ao excluir, tanto a saída quanto a entrada correspondentes serão removidas.`;
    } else if (t.parcela) {
        mensagem = `"${t.descricao}" é uma compra em ${t.totalParcelas} parcelas. Ao excluir, todas as parcelas serão removidas.`;
    }

    confirmarExclusao({
        titulo: 'Excluir lançamento',
        mensagem,
        excluir: () => Transacao_Excluir(t.id),
        aoExcluir: async retorno => {
            const { desfazerId } = extrairDadosRetorno(retorno);
            limparAlertas('#alertas');
            mostrarDesfazer(t.transferenciaId ? 'Transferência excluída.' : t.parcela ? 'Compra excluída.' : 'Lançamento excluído.', async () => {
                try {
                    await recarregar(await Transacao_DesfazerExclusao(desfazerId));
                } catch (falha) {
                    mostrarErroApi('#alertas', falha, 'Não foi possível desfazer a exclusão.');
                }
            });
            await recarregar({});
        },
        erro: 'Não foi possível excluir o lançamento.'
    });
}
