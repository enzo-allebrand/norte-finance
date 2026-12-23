// Extrato: filtros, resumo do período filtrado, lançamentos (novo/editar/excluir).
// Query string aceita: contaId, categoriaId (filtros iniciais) e novo=1 (abre o formulário).
const estado = {
    contas: [],
    categorias: [],
    transacoes: [],
    editandoId: null,
    tipo: 'D',
    filtro: { contaId: '', categoriaId: '', tipo: '', dataInicio: '', dataFim: '', busca: '' }
};

$(function () {
    estado.filtro.contaId = obterParametroUrl('contaId') || '';
    estado.filtro.categoriaId = obterParametroUrl('categoriaId') || '';

    $('#btnNovo, #btnRegistrarVazio').on('click', abrirNovo);
    $('#btnFiltros').on('click', alternarPainelFiltros);
    $('#btnAplicarFiltros').on('click', buscarTransacoes);
    $('#btnLimparFiltrosPainel, #btnLimparFiltrosVazio').on('click', limparFiltros);

    $('#filtroBusca').on('keyup', function (evento) {
        if (evento.key === 'Enter') {
            estado.filtro.busca = $(this).val();
            buscarTransacoes();
        }
    });

    $('[data-filtro-tipo]').on('click', function () {
        estado.filtro.tipo = String($(this).data('filtro-tipo'));
        buscarTransacoes();
    });

    $('#filtroConta').on('change', function () { estado.filtro.contaId = $(this).val(); buscarTransacoes(); });
    $('#filtroCategoria').on('change', function () { estado.filtro.categoriaId = $(this).val(); buscarTransacoes(); });
    $('#filtroDataInicio').on('change', function () { estado.filtro.dataInicio = $(this).val(); buscarTransacoes(); });
    $('#filtroDataFim').on('change', function () { estado.filtro.dataFim = $(this).val(); buscarTransacoes(); });

    $('#chipsFiltros').on('click', '[data-remover-filtro]', function () {
        $(this).data('remover-filtro').split(',').forEach(chave => { estado.filtro[chave] = ''; });
        buscarTransacoes();
    });

    $('#listaTransacoes').on('click', '[data-editar]', function () {
        editar(Number($(this).data('editar')));
    });
    $('#listaTransacoes').on('click', '[data-excluir]', function () {
        solicitarExclusao(Number($(this).data('excluir')));
    });

    $('#modalLancamento [data-tipo]').on('click', function () {
        alterarTipo(String($(this).data('tipo')));
    });
    $('#modalLancamento [data-fechar-modal]').on('click', () => fecharModal('#modalLancamento'));
    $('#modalLancamento').on('modal:fechado', () => {
        estado.editandoId = null;
        renderizarLista();
    });
    $('#formLancamento').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });

    carregarBaseETransacoes(obterParametroUrl('novo') === '1');
});

async function carregarBaseETransacoes(abrirFormulario) {
    try {
        const [contas, categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
        estado.contas = contas;
        estado.categorias = categorias;
        preencherSelectsFiltro();
        await buscarTransacoes();

        if (abrirFormulario) {
            abrirNovo();
        }
    } catch (erro) {
        $('#carregando').oculto(true);
        mostrarErroApi('#alertas', erro, 'Erro ao carregar dados iniciais.');
    }
}

function preencherSelectsFiltro() {
    const opcoesContas = estado.contas.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join('');
    const opcoesCategorias = estado.categorias.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join('');
    $('#filtroConta').html('<option value="">Todas as contas</option>' + opcoesContas);
    $('#filtroCategoria').html('<option value="">Todas as categorias</option>' + opcoesCategorias);
}

const sequenciaBuscas = criarSequenciaBuscas();

async function buscarTransacoes(silencioso) {
    sincronizarCamposFiltro();
    if (!silencioso) {
        $('#carregando').oculto(false);
        $('#vazio, #listaTransacoes').oculto(true);
    }

    const busca = sequenciaBuscas.proxima();
    try {
        const transacoes = await Transacao_Listar(estado.filtro);
        if (!sequenciaBuscas.ehUltima(busca)) {
            return;
        }
        estado.transacoes = transacoes;
        renderizarLista();
    } catch (erro) {
        if (sequenciaBuscas.ehUltima(busca)) {
            mostrarErroApi('#alertas', erro, 'Erro ao buscar lançamentos.');
        }
    } finally {
        if (sequenciaBuscas.ehUltima(busca)) {
            $('#carregando').oculto(true);
        }
    }
}

/* ===== Filtros ===== */

function filtrosExtrasAtivos() {
    const f = estado.filtro;
    return [f.contaId, f.categoriaId, f.dataInicio, f.dataFim].filter(Boolean).length;
}

function temQualquerFiltro() {
    return filtrosExtrasAtivos() > 0 || Boolean(estado.filtro.tipo) || Boolean(String(estado.filtro.busca || '').trim());
}

function alternarPainelFiltros() {
    const abrir = $('#painelFiltros').prop('hidden');
    $('#painelFiltros').oculto(!abrir);
    $('#btnFiltros').attr('aria-expanded', String(abrir));
    sincronizarCamposFiltro();
}

function limparFiltros() {
    estado.filtro = { contaId: '', categoriaId: '', tipo: '', dataInicio: '', dataFim: '', busca: '' };
    buscarTransacoes();
}

// Reflete o estado dos filtros nos campos, pílulas, contador e chips.
function sincronizarCamposFiltro() {
    const f = estado.filtro;
    $('#filtroBusca').val(f.busca);
    $('#filtroConta').val(f.contaId);
    $('#filtroCategoria').val(f.categoriaId);
    $('#filtroDataInicio').val(f.dataInicio);
    $('#filtroDataFim').val(f.dataFim);

    $('[data-filtro-tipo]').each(function () {
        $(this).toggleClass('active', String($(this).data('filtro-tipo')) === f.tipo);
    });

    // O botão Relatório leva os mesmos filtros.
    const paramsRelatorio = new URLSearchParams();
    Object.entries(f).forEach(([chave, valor]) => {
        if (valor !== null && valor !== undefined && String(valor).trim() !== '') {
            paramsRelatorio.append(chave, String(valor).trim());
        }
    });
    $('#btnRelatorio').attr('href', '/relatorio' + (paramsRelatorio.toString() ? '?' + paramsRelatorio.toString() : ''));

    const extras = filtrosExtrasAtivos();
    $('#rotuloFiltros').text(extras > 0 ? `Filtros (${extras})` : 'Filtros');
    $('#btnFiltros').toggleClass('active', extras > 0 || !$('#painelFiltros').prop('hidden'));
    $('#btnLimparFiltrosPainel').oculto(!temQualquerFiltro());

    const chips = [];
    const conta = estado.contas.find(c => String(c.id) === String(f.contaId));
    const categoria = estado.categorias.find(c => String(c.id) === String(f.categoriaId));
    if (f.contaId && conta) {
        chips.push(htmlChip(`Conta: ${conta.descricao}`, 'contaId', 'Remover filtro de conta'));
    }
    if (f.categoriaId && categoria) {
        chips.push(htmlChip(`Categoria: ${categoria.descricao}`, 'categoriaId', 'Remover filtro de categoria'));
    }
    if (f.dataInicio || f.dataFim) {
        const periodo = `Período: ${f.dataInicio ? formatarData(f.dataInicio) : '...'} até ${f.dataFim ? formatarData(f.dataFim) : '...'}`;
        chips.push(htmlChip(periodo, 'dataInicio,dataFim', 'Remover filtro de período'));
    }
    $('#chipsFiltros').html(chips.join('')).oculto(chips.length === 0);
}

function htmlChip(texto, chaves, rotulo) {
    return `<span class="chip"><span>${escaparHTML(texto)}</span><button type="button" data-remover-filtro="${chaves}" aria-label="${rotulo}">×</button></span>`;
}

/* ===== Lista e resumo ===== */

function renderizarLista() {
    const lista = estado.transacoes;
    const receitas = lista.filter(t => t.tipo === 'R').reduce((soma, t) => soma + Number(t.valor), 0);
    const despesas = lista.filter(t => t.tipo === 'D').reduce((soma, t) => soma + Number(t.valor), 0);
    const saldo = receitas - despesas;

    $('#resumoEntradas').text('+' + formatarMoeda(receitas));
    $('#resumoSaidas').text('-' + formatarMoeda(despesas));
    $('#resumoSaldo').text(formatarMoeda(saldo)).toggleClass('positive', saldo > 0).toggleClass('negative', saldo < 0);

    const vazio = lista.length === 0;
    $('#vazio').oculto(!vazio);
    $('#btnLimparFiltrosVazio').oculto(!temQualquerFiltro());
    $('#btnRegistrarVazio').oculto(temQualquerFiltro());
    $('#listaTransacoes').oculto(vazio).html(lista.map(htmlTransacao).join(''));
}

function htmlTransacao(t) {
    const receita = t.tipo === 'R';
    const editando = estado.editandoId === t.id && !$('#modalLancamento').prop('hidden');
    const botaoEditar = t.transferenciaId ? '' : `
        <button type="button" class="row-icon-btn" data-editar="${t.id}" title="Editar" aria-label="Editar lançamento">${ICONES.editar}</button>`;

    return `
        <div class="feed-row${editando ? ' feed-row-editing' : ''}">
            <div class="feed-left">
                ${htmlIconeTransacao(t)}
                <div class="feed-body">
                    <div class="feed-title-line">
                        <span class="feed-title">${escaparHTML(t.descricao)}</span>
                        ${t.transferenciaId ? '<span class="badge badge-transfer">Transferência</span>' : ''}
                        ${t.lancamentoFixoId ? '<span class="badge badge-fixo" title="Gerado por um lançamento fixo">Fixo</span>' : ''}
                    </div>
                    <span class="feed-meta">${escaparHTML(t.categoriaDescricao)} · ${escaparHTML(t.contaDescricao)} · ${formatarDataHora(t.dataTransacao)}</span>
                </div>
            </div>
            <div class="feed-right">
                <span class="feed-amount num ${receita ? 'positive' : 'negative'}">${receita ? '+' : '-'} ${formatarMoeda(t.valor)}</span>
                <div class="row-actions">
                    ${botaoEditar}
                    <button type="button" class="row-icon-btn row-icon-btn-danger" data-excluir="${t.id}" title="Excluir" aria-label="Excluir lançamento">${ICONES.excluir}</button>
                </div>
            </div>
        </div>`;
}

/* ===== Formulário ===== */

function categoriasCompativeis() {
    return estado.categorias.filter(c => c.tipo === 'A' || c.tipo === estado.tipo);
}

function alterarTipo(tipo) {
    estado.tipo = tipo;
    $('#modalLancamento [data-tipo="D"]').toggleClass('active-expense', tipo === 'D').attr('aria-checked', String(tipo === 'D'));
    $('#modalLancamento [data-tipo="R"]').toggleClass('active-income', tipo === 'R').attr('aria-checked', String(tipo === 'R'));
    preencherCategoriasFormulario();
}

function preencherCategoriasFormulario(preferida) {
    const compativeis = categoriasCompativeis();
    const atual = preferida || $('#categoriaId').val();

    $('#categoriaId').html(compativeis.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join(''));
    if (atual && compativeis.some(c => String(c.id) === String(atual))) {
        $('#categoriaId').val(String(atual));
    }

    const semCategoria = compativeis.length === 0;
    $('#categoriaId').oculto(semCategoria);
    $('#avisoSemCategoria').oculto(!semCategoria);
    $('#btnSalvar').prop('disabled', semCategoria);
}

function preencherContasFormulario(contaId) {
    $('#contaId').html(estado.contas
        .map(c => `<option value="${c.id}">${escaparHTML(c.descricao)} (${escaparHTML(formatarMoeda(c.saldoAtual))})</option>`)
        .join(''));
    if (contaId) {
        $('#contaId').val(String(contaId));
    }
}

function prepararFormulario(transacao) {
    limparAlertas('#alertasModal');
    const semContas = estado.contas.length === 0;
    $('#avisoSemContas').oculto(!semContas);
    $('#formLancamento').oculto(semContas);

    estado.editandoId = transacao ? transacao.id : null;
    $('#tituloModalLancamento').text(transacao ? 'Editar lançamento' : 'Novo lançamento');
    $('#btnSalvar').text(transacao ? 'Salvar' : 'Registrar');

    preencherContasFormulario(transacao ? transacao.contaId : (estado.filtro.contaId || (estado.contas[0] && estado.contas[0].id)));
    $('#valor').val(transacao ? transacao.valor : '');
    $('#descricao').val(transacao ? transacao.descricao : '');
    $('#dataTransacao').val(transacao ? String(transacao.dataTransacao).slice(0, 16) : agoraParaInput());

    estado.tipo = transacao ? transacao.tipo : 'D';
    $('#categoriaId').empty();
    alterarTipo(estado.tipo);
    preencherCategoriasFormulario(transacao ? transacao.categoriaId : estado.filtro.categoriaId);
}

function abrirNovo() {
    prepararFormulario(null);
    abrirModal('#modalLancamento');
    renderizarLista();
}

function editar(id) {
    const transacao = estado.transacoes.find(t => t.id === id);
    if (!transacao) {
        return;
    }
    prepararFormulario(transacao);
    abrirModal('#modalLancamento');
    renderizarLista();
}

async function salvar() {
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
        tipo: estado.tipo,
        dataTransacao: dataHoraInputParaApi($('#dataTransacao').val()),
        contaId,
        categoriaId
    };

    const id = estado.editandoId;
    const $botao = $('#btnSalvar');
    limparAlertas('#alertasModal');
    definirModalOcupado('#modalLancamento', true);
    definirBotaoCarregando($botao, true, 'Salvando...');
    $('#modalLancamento [data-fechar-modal]').prop('disabled', true);

    try {
        const retorno = id ? await Transacao_Alterar(id, payload) : await Transacao_Incluir(payload);
        definirModalOcupado('#modalLancamento', false);
        fecharModal('#modalLancamento');
        estado.editandoId = null;
        mostrarAlerta('#alertas', 'success', retorno.message || 'Lançamento salvo com sucesso.');
        await atualizarContasELista();
    } catch (erro) {
        mostrarErroApi('#alertasModal', erro, id ? 'Não foi possível atualizar o lançamento.' : 'Não foi possível registrar o lançamento.');
    } finally {
        definirModalOcupado('#modalLancamento', false);
        definirBotaoCarregando($botao, false);
        $('#modalLancamento [data-fechar-modal]').prop('disabled', false);
    }
}

function solicitarExclusao(id) {
    const t = estado.transacoes.find(x => x.id === id);
    if (!t) {
        return;
    }

    const mensagem = t.transferenciaId
        ? `O lançamento "${t.descricao}" faz parte de uma transferência entre contas. Ao excluir, tanto a saída quanto a entrada correspondentes serão removidas.`
        : `Tem certeza que deseja excluir o lançamento "${t.descricao}" no valor de ${formatarMoeda(t.valor)}? Esta ação não pode ser desfeita.`;

    confirmarAcao({
        titulo: 'Excluir lançamento',
        mensagem,
        textoConfirmar: 'Excluir',
        aoConfirmar: async () => {
            try {
                const retorno = await Transacao_Excluir(id);
                if (estado.editandoId === id) {
                    fecharModal('#modalLancamento');
                    estado.editandoId = null;
                }
                mostrarAlerta('#alertas', 'success', retorno.message || 'Lançamento excluído com sucesso.');
                await atualizarContasELista();
            } catch (erro) {
                mostrarErroApi('#alertas', erro, 'Não foi possível excluir o lançamento.');
            }
        }
    });
}

async function atualizarContasELista() {
    try {
        estado.contas = await Conta_Listar();
    } catch (e) {
        // Os saldos do formulário ficam os anteriores; a lista abaixo mostra o erro, se houver.
    }
    await buscarTransacoes(true);
}
