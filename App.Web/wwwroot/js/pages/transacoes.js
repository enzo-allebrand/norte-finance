// Extrato: filtros, resumo do período filtrado, lançamentos (novo/editar/excluir).
// Query string aceita: contaId, categoriaId (filtros iniciais) e novo=1 (abre o formulário).
const TAMANHO_PAGINA = 50;
const MAXIMO_PAGINA = 500;

const estado = {
    contas: [],
    categorias: [],
    transacoes: [],
    // Do filtro inteiro, não só do que já foi carregado.
    totais: { quantidade: 0, totalReceitas: 0, totalDespesas: 0 },
    buscando: false,
    carregandoMais: false,
    filtro: { contaId: '', categoriaId: '', tipo: '', dataInicio: '', dataFim: '', busca: '', futuros: false }
};

$(function () {
    estado.filtro.contaId = obterParametroUrl('contaId') || '';
    estado.filtro.categoriaId = obterParametroUrl('categoriaId') || '';

    $('#btnNovo, #btnRegistrarVazio').on('click', abrirNovo);
    $('#btnCarregarMais').on('click', carregarMais);
    $('#btnFiltros').on('click', alternarPainelFiltros);
    $('#btnFuturos').on('click', () => {
        estado.filtro.futuros = !estado.filtro.futuros;
        buscarTransacoes();
    });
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
    $('#listaTransacoes').on('click', '[data-repetir]', function () {
        const transacao = estado.transacoes.find(t => t.id === Number($(this).data('repetir')));
        if (transacao) {
            repetirLancamento(transacao, estado.contas, estado.categorias);
        }
    });
    $('#listaTransacoes').on('click', '[data-excluir]', function () {
        solicitarExclusao(Number($(this).data('excluir')));
    });

    configurarFormLancamento({
        aoSalvar: concluirAlteracao,
        aoFechar: renderizarLista
    });

    carregarBaseETransacoes(consumirParametroUrl('novo') === '1');
});

async function carregarBaseETransacoes(abrirFormulario) {
    try {
        const [contas, categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
        estado.contas = contas;
        estado.categorias = categorias;
        preencherSelectsFiltro();
        $('#btnNovo, #btnRegistrarVazio').prop('disabled', false);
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
    $('#filtroConta').html('<option value="">Todas as contas</option>' + htmlOpcoes(estado.contas));
    $('#filtroCategoria').html('<option value="">Todas as categorias</option>' + htmlOpcoes(estado.categorias));
}

const sequenciaBuscas = criarSequenciaBuscas();

// Sem data final, o extrato vai até hoje; "Futuros" inclui as próximas parcelas do cartão.
function filtroParaApi() {
    const { futuros, ...filtro } = estado.filtro;
    return { ...filtro, semFuturos: !futuros };
}

async function buscarTransacoes(silencioso) {
    sincronizarCamposFiltro();
    if (!silencioso) {
        $('#carregando').oculto(false);
        $('#vazio, #listaTransacoes').oculto(true);
    }

    const busca = sequenciaBuscas.proxima();
    // "Carregar mais" no meio de uma busca somaria a página nova à lista antiga.
    estado.buscando = true;
    atualizarBotaoMais();
    try {
        // Atualização silenciosa: traz de volta tudo que já estava na tela.
        const tamanho = silencioso
            ? Math.min(MAXIMO_PAGINA, Math.max(TAMANHO_PAGINA, Math.ceil(estado.transacoes.length / TAMANHO_PAGINA) * TAMANHO_PAGINA))
            : TAMANHO_PAGINA;
        const pagina = await Transacao_Listar(filtroParaApi(), 1, tamanho);
        if (!sequenciaBuscas.ehUltima(busca)) {
            return;
        }
        estado.transacoes = pagina.itens;
        estado.totais = pagina;
        renderizarLista();
    } catch (erro) {
        if (sequenciaBuscas.ehUltima(busca)) {
            mostrarErroApi('#alertas', erro, 'Erro ao buscar lançamentos.');
        }
    } finally {
        if (sequenciaBuscas.ehUltima(busca)) {
            $('#carregando').oculto(true);
            estado.buscando = false;
            atualizarBotaoMais();
        }
    }
}

function atualizarBotaoMais() {
    $('#btnCarregarMais').prop('disabled', estado.buscando || estado.carregandoMais);
}

async function carregarMais() {
    if (estado.buscando || estado.carregandoMais) {
        return;
    }
    estado.carregandoMais = true;
    const busca = sequenciaBuscas.proxima();
    const $botao = $('#btnCarregarMais');
    definirBotaoCarregando($botao, true, 'Carregando...');
    try {
        const pagina = await Transacao_Listar(filtroParaApi(), Math.floor(estado.transacoes.length / TAMANHO_PAGINA) + 1, TAMANHO_PAGINA);
        if (sequenciaBuscas.ehUltima(busca)) {
            // Lançamento excluído em outra tela puxa as páginas para trás e pularia itens: busca tudo de novo.
            if (pagina.quantidade < estado.totais.quantidade) {
                await buscarTransacoes(true);
                return;
            }
            // Lançamento criado em outra tela desloca as páginas: não repete o que já está aqui.
            const conhecidos = new Set(estado.transacoes.map(t => t.id));
            estado.transacoes = estado.transacoes.concat(pagina.itens.filter(t => !conhecidos.has(t.id)));
            estado.totais = pagina;
            renderizarLista();
        }
    } catch (erro) {
        if (sequenciaBuscas.ehUltima(busca)) {
            mostrarErroApi('#alertas', erro, 'Erro ao carregar mais lançamentos.');
        }
    } finally {
        definirBotaoCarregando($botao, false);
        estado.carregandoMais = false;
        atualizarBotaoMais();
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
    estado.filtro = { contaId: '', categoriaId: '', tipo: '', dataInicio: '', dataFim: '', busca: '', futuros: false };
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

    $('#btnFuturos').toggleClass('active', f.futuros).attr('aria-pressed', String(f.futuros)).oculto(Boolean(f.dataFim));

    // O botão Relatório leva os mesmos filtros. Sem filtro nenhum, ele abre no período padrão dele.
    const { futuros, ...filtroRelatorio } = f;
    if (!futuros && !f.dataFim && (f.dataInicio || f.contaId || f.categoriaId)) {
        filtroRelatorio.dataFim = hojeIso();
    }
    $('#btnRelatorio').attr('href', '/relatorio' + montarQueryString(filtroRelatorio));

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
    const receitas = Number(estado.totais.totalReceitas);
    const despesas = Number(estado.totais.totalDespesas);
    const saldo = receitas - despesas;

    $('#resumoEntradas').text('+' + formatarMoeda(receitas));
    $('#resumoSaidas').text('-' + formatarMoeda(despesas));
    $('#resumoSaldo').text(formatarMoeda(saldo)).toggleClass('positive', saldo > 0).toggleClass('negative', saldo < 0);

    const vazio = lista.length === 0;
    $('#rodapeLista').oculto(lista.length >= estado.totais.quantidade);
    $('#contagemLista').text(`${lista.length} de ${estado.totais.quantidade}`);
    $('#vazio').oculto(!vazio);
    $('#btnLimparFiltrosVazio').oculto(!temQualquerFiltro());
    $('#btnRegistrarVazio').oculto(temQualquerFiltro());
    $('#listaTransacoes').oculto(vazio).html(lista.map(t => htmlLinhaLancamento(t, formatarDataHora(t.dataTransacao))).join(''));
}

/* ===== Novo, editar e excluir (formulário em js/core/lancamentos.js) ===== */

function abrirNovo() {
    abrirFormLancamento(null, estado.contas, estado.categorias, {
        contaId: estado.filtro.contaId,
        categoriaId: estado.filtro.categoriaId
    });
    renderizarLista();
}

function editar(id) {
    const transacao = estado.transacoes.find(t => t.id === id);
    if (transacao) {
        abrirFormLancamento(transacao, estado.contas, estado.categorias);
        renderizarLista();
    }
}

function solicitarExclusao(id) {
    const transacao = estado.transacoes.find(t => t.id === id);
    if (transacao) {
        confirmarExclusaoLancamento(transacao, concluirAlteracao);
    }
}

async function concluirAlteracao(retorno) {
    if (retorno.message) {
        mostrarAlerta('#alertas', 'success', retorno.message);
    }
    await atualizarContasELista();
}

async function atualizarContasELista() {
    try {
        estado.contas = await Conta_Listar();
    } catch (e) {
        // Os saldos do formulário ficam os anteriores; a lista abaixo mostra o erro, se houver.
    }
    await buscarTransacoes(true);
}
