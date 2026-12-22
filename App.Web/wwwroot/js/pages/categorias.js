// Categorias: filtro por natureza e cadastro/edição/exclusão.
let categorias = [];
let filtroTipo = 'ALL';
let categoriaEditandoId = null;
let tipoFormulario = 'A';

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

    carregarCategorias();
});

async function carregarCategorias(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    try {
        categorias = await Categoria_Listar();
        renderizar();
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

function htmlCategoria(cat) {
    const classeIcone = cat.tipo === 'R' ? 'feed-icon-income' : (cat.tipo === 'D' ? 'feed-icon-expense' : 'feed-icon-neutral');
    const editando = categoriaEditandoId === cat.id;

    return `
        <div class="feed-row${editando ? ' feed-row-editing' : ''}">
            <div class="feed-left">
                <span class="feed-icon ${classeIcone}" aria-hidden="true">${ICONES.categoria}</span>
                <div class="feed-body">
                    <a href="/transacoes?categoriaId=${encodeURIComponent(cat.id)}" class="feed-title">${escaparHTML(cat.descricao)}</a>
                    <span class="feed-meta">${rotuloTipo(cat.tipo)}</span>
                </div>
            </div>
            <div class="feed-right">
                <div class="row-actions">
                    <button type="button" class="row-icon-btn" data-editar="${cat.id}" title="Editar categoria" aria-label="Editar categoria">${ICONES.editar}</button>
                    <button type="button" class="row-icon-btn row-icon-btn-danger" data-excluir="${cat.id}" title="Excluir categoria" aria-label="Excluir categoria">${ICONES.excluir}</button>
                </div>
            </div>
        </div>`;
}

function definirTipoFormulario(tipo) {
    tipoFormulario = tipo;
    const $botoes = $('#modalCategoria [data-tipo]');
    $botoes.removeClass('active active-income active-expense').attr('aria-checked', 'false');
    const $selecionado = $botoes.filter(`[data-tipo="${tipo}"]`).attr('aria-checked', 'true');
    $selecionado.addClass(tipo === 'R' ? 'active-income' : (tipo === 'D' ? 'active-expense' : 'active'));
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
    const $botao = $('#btnSalvar');

    limparAlertas('#alertasModal');
    definirModalOcupado('#modalCategoria', true);
    definirBotaoCarregando($botao, true, 'Salvando...');

    try {
        const retorno = id ? await Categoria_Alterar(id, payload) : await Categoria_Incluir(payload);
        definirModalOcupado('#modalCategoria', false);
        fecharModal('#modalCategoria');
        mostrarAlerta('#alertas', 'success', retorno.message || 'Categoria salva com sucesso.');
        await carregarCategorias(true);
    } catch (erro) {
        mostrarErroApi('#alertasModal', erro, 'Não foi possível salvar a categoria.');
    } finally {
        definirModalOcupado('#modalCategoria', false);
        definirBotaoCarregando($botao, false);
    }
}

function solicitarExclusao(categoria) {
    if (!categoria) {
        return;
    }

    confirmarAcao({
        titulo: 'Excluir categoria',
        mensagem: `Deseja excluir a categoria "${categoria.descricao}"? Categorias vinculadas a lançamentos não podem ser removidas.`,
        textoConfirmar: 'Excluir',
        aoConfirmar: async () => {
            try {
                const retorno = await Categoria_Excluir(categoria.id);
                mostrarAlerta('#alertas', 'success', retorno.message || 'Categoria excluída com sucesso.');
                await carregarCategorias(true);
            } catch (erro) {
                mostrarErroApi('#alertas', erro, 'Não foi possível excluir a categoria.');
            }
        }
    });
}
