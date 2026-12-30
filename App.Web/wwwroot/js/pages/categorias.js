// Categorias: filtro por natureza e cadastro/edição/exclusão.
let categorias = [];
let filtroTipo = 'ALL';
let regrasCategoria = { regras: [], padraoDespesaId: null, padraoReceitaId: null };
let categoriaEditandoId = null;
let tipoFormulario = 'A';
const sequenciaCategorias = criarSequenciaBuscas();

$(function () {
    $('#btnNova').on('click', () => abrirFormulario(null));
    $('#modalCategoria [data-fechar-modal]').on('click', () => fecharModal('#modalCategoria'));
    $('#modalCategoria').on('modal:fechado', () => {
        categoriaEditandoId = null;
        renderizar();
    });
    $('#formCategoria').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });

    $('[data-filtro-tipo]').on('click', function () {
        filtroTipo = String($(this).data('filtro-tipo'));
        renderizar();
    });

    $('#modalCategoria [data-tipo]').on('click', function () {
        definirTipoFormulario(String($(this).data('tipo')));
    });

    $('#listaCategorias').on('click', '[data-editar]', function () {
        abrirFormulario(categorias.find(c => c.id === Number($(this).data('editar'))));
    });
    $('#listaCategorias').on('click', '[data-excluir]', function () {
        solicitarExclusao(categorias.find(c => c.id === Number($(this).data('excluir'))));
    });

    configurarFormRegra(async retorno => {
        mostrarAlerta('#alertasRegras', 'success', retorno.message);
        await carregarCategorias(true);
    });
    $('#btnNovaRegra').on('click', () => abrirFormRegra({}, categorias));
    $('#listaRegras').on('click', '[data-editar]', function () {
        abrirFormRegra(buscarRegra(this, 'editar'), categorias);
    });
    $('#listaRegras').on('click', '[data-excluir]', function () {
        excluirRegra(buscarRegra(this, 'excluir'));
    });
    $('#padraoDespesa, #padraoReceita').on('change', salvarPadroes);

    carregarCategorias();
});

function buscarRegra(botao, chave) {
    return regrasCategoria.regras.find(r => r.id === Number($(botao).data(chave)));
}

// Duas gravações seguidas: a lista mais antiga não pode chegar por último.
async function carregarCategorias(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    const busca = sequenciaCategorias.proxima();
    try {
        const [lista, regras] = await Promise.all([Categoria_Listar(), RegraCategoria_Listar()]);
        if (!sequenciaCategorias.ehUltima(busca)) {
            return;
        }
        categorias = lista;
        regrasCategoria = regras;
        renderizar();
        renderizarRegras();
        // A seção só aparece agora: o link da importação (#automaticas) rola até ela na primeira carga.
        if (!silencioso && window.location.hash === '#automaticas') {
            $('#automaticas')[0].scrollIntoView();
        }
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar categorias.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function rotuloTipo(tipo) {
    if (tipo === 'R') {
        return 'Receita';
    }
    if (tipo === 'D') {
        return 'Despesa';
    }
    return 'Ambos';
}

function renderizar() {
    ['R', 'D', 'A'].forEach(tipo => $(`[data-contagem="${tipo}"]`).text(categorias.filter(c => c.tipo === tipo).length));
    $('[data-contagem="ALL"]').text(categorias.length);
    $('[data-filtro-tipo]').each(function () {
        $(this).toggleClass('active', String($(this).data('filtro-tipo')) === filtroTipo);
    });

    const filtradas = filtroTipo === 'ALL' ? categorias : categorias.filter(c => c.tipo === filtroTipo);
    $('#vazio').oculto(filtradas.length > 0);
    $('#listaCategorias').oculto(filtradas.length === 0).html(filtradas.map(htmlCategoria).join(''));
}

function renderizarRegras() {
    const { regras, padraoDespesaId, padraoReceitaId } = regrasCategoria;
    $('#automaticas').oculto(categorias.length === 0);
    [['#padraoDespesa', 'D', padraoDespesaId], ['#padraoReceita', 'R', padraoReceitaId]].forEach(([seletor, tipo, id]) => {
        $(seletor).html('<option value="">Deixar sem categoria</option>' + htmlOpcoes(categorias.filter(c => c.tipo === 'A' || c.tipo === tipo)))
            .val(id ? String(id) : '');
    });
    $('#semRegras').oculto(regras.length > 0);
    $('#listaRegras').html(regras.map(r => htmlLinhaFeed({
        icone: `<span class="feed-icon feed-icon-neutral" aria-hidden="true">${ICONES.categoria}</span>`,
        titulo: r.texto,
        meta: r.categoriaDescricao,
        acoes: htmlBotaoEditar(r.id, 'regra') + htmlBotaoExcluir(r.id, 'regra')
    })).join(''));
}

async function salvarPadroes() {
    const $campos = $('#padraoDespesa, #padraoReceita').prop('disabled', true);
    try {
        const retorno = await RegraCategoria_SalvarPadrao({
            padraoDespesaId: numeroOuNulo($('#padraoDespesa').val()),
            padraoReceitaId: numeroOuNulo($('#padraoReceita').val())
        });
        mostrarAlerta('#alertasRegras', 'success', retorno.message);
    } catch (erro) {
        mostrarErroApi('#alertasRegras', erro, 'Não foi possível salvar as categorias padrão.');
    } finally {
        $campos.prop('disabled', false);
        await carregarCategorias(true);
    }
}

function excluirRegra(regra) {
    confirmarExclusao({
        titulo: 'Excluir regra',
        mensagem: `Deseja excluir a regra "${regra.texto}"? Os lançamentos já importados não mudam.`,
        excluir: () => RegraCategoria_Excluir(regra.id),
        aoExcluir: async retorno => {
            mostrarAlerta('#alertasRegras', 'success', retorno.message);
            await carregarCategorias(true);
        },
        erro: 'Não foi possível excluir a regra.'
    });
}

function htmlCategoria(cat) {
    const classeIcone = cat.tipo === 'R' ? 'feed-icon-income' : (cat.tipo === 'D' ? 'feed-icon-expense' : 'feed-icon-neutral');

    return htmlLinhaFeed({
        classe: categoriaEditandoId === cat.id ? 'feed-row-editing' : '',
        icone: `<span class="feed-icon ${classeIcone}" aria-hidden="true">${ICONES.categoria}</span>`,
        titulo: cat.descricao,
        href: `/transacoes?categoriaId=${encodeURIComponent(cat.id)}`,
        meta: rotuloTipo(cat.tipo),
        acoes: htmlBotaoEditar(cat.id, 'categoria') + htmlBotaoExcluir(cat.id, 'categoria')
    });
}

function definirTipoFormulario(tipo) {
    tipoFormulario = tipo;
    marcarTipoNoModal('#modalCategoria', tipo);
}

function abrirFormulario(categoria) {
    categoriaEditandoId = categoria ? categoria.id : null;
    limparAlertas('#alertasModal');
    $('#tituloModalCategoria').text(categoria ? 'Editar categoria' : 'Nova categoria');
    $('#btnSalvar').text(categoria ? 'Salvar' : 'Cadastrar');
    $('#descricao').val(categoria ? categoria.descricao : '');
    definirTipoFormulario(categoria ? categoria.tipo : 'A');
    abrirModal('#modalCategoria');
    renderizar();
}

async function salvar() {
    const descricao = $('#descricao').val().trim();
    if (!descricao) {
        mostrarAlerta('#alertasModal', 'error', 'Informe o nome da categoria.');
        return;
    }

    const payload = { descricao, tipo: tipoFormulario };
    const id = categoriaEditandoId;
    await salvarNoModal({
        modal: '#modalCategoria',
        gravar: () => id ? Categoria_Alterar(id, payload) : Categoria_Incluir(payload),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível salvar a categoria.'
    });
}

function solicitarExclusao(categoria) {
    if (!categoria) {
        return;
    }

    confirmarExclusao({
        titulo: 'Excluir categoria',
        mensagem: `Deseja excluir a categoria "${categoria.descricao}"? Categorias vinculadas a lançamentos não podem ser removidas.`,
        excluir: () => Categoria_Excluir(categoria.id),
        aoExcluir: concluirAlteracao,
        erro: 'Não foi possível excluir a categoria.'
    });
}

async function concluirAlteracao(retorno) {
    mostrarAlerta('#alertas', 'success', retorno.message);
    await carregarCategorias(true);
}
