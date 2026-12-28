// Importação do extrato do banco: lê o arquivo aqui, a API interpreta, o usuário confere e só então grava.
const TAMANHO_MAXIMO = 2 * 1024 * 1024;

const importacao = {
    contas: [],
    categorias: [],
    contaId: null,
    // Itens da API + marcado (importar ou não).
    itens: []
};

$(function () {
    $('#formArquivo').on('submit', function (evento) {
        evento.preventDefault();
        analisar();
    });
    $('#btnInverter').on('click', inverterTipos);
    $('#btnImportar').on('click', importar);
    $('#marcarTodos').on('change', function () {
        importacao.itens.forEach(item => { item.marcado = this.checked; });
        renderizar();
    });
    $('#listaItens').on('change', '[data-marcar]', function () {
        importacao.itens[Number($(this).data('marcar'))].marcado = this.checked;
        atualizarSelecao();
    });
    $('#listaItens').on('change', '[data-categoria]', function () {
        escolherCategoria(Number($(this).data('categoria')), numeroOuNulo(this.value));
    });
    $('#listaItens').on('change', '[data-descricao]', function () {
        importacao.itens[Number($(this).data('descricao'))].descricao = this.value.trim();
    });

    carregarBase();
});

async function carregarBase() {
    try {
        [importacao.contas, importacao.categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
        $('#contaId').html(htmlOpcoes(importacao.contas));
        if (importacao.contas.length === 0 || importacao.categorias.length === 0) {
            mostrarAlerta('#alertas', 'warning', 'Cadastre uma conta e as categorias antes de importar.');
            return;
        }
        $('#btnAnalisar').prop('disabled', false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas e categorias.');
    }
}

// Bancos exportam em UTF-8 ou em Windows-1252: tenta o primeiro de forma estrita.
async function lerArquivo(arquivo) {
    const bytes = await arquivo.arrayBuffer();
    try {
        return new TextDecoder('utf-8', { fatal: true }).decode(bytes);
    } catch (e) {
        return new TextDecoder('windows-1252').decode(bytes);
    }
}

async function analisar() {
    const arquivo = $('#arquivo')[0].files[0];
    if (!arquivo) {
        mostrarAlerta('#alertas', 'error', 'Escolha o arquivo do extrato.');
        return;
    }
    if (arquivo.size > TAMANHO_MAXIMO) {
        mostrarAlerta('#alertas', 'error', 'Arquivo grande demais. Exporte um período menor.');
        return;
    }

    limparAlertas('#alertas');
    $('#revisao').oculto(true);
    const $botao = $('#btnAnalisar');
    definirBotaoCarregando($botao, true, 'Lendo...');
    try {
        importacao.contaId = numeroOuNulo($('#contaId').val());
        const analise = await Importacao_Analisar(importacao.contaId, await lerArquivo(arquivo));
        importacao.itens = analise.itens.map(item => ({ ...item, marcado: !item.duplicado }));
        renderizar();
        $('#revisao').oculto(false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível ler o arquivo.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}

/* ===== Conferência ===== */

function renderizar() {
    const itens = importacao.itens;
    const opcoes = {};
    ['R', 'D'].forEach(tipo => {
        opcoes[tipo] = '<option value="">Escolha a categoria</option>'
            + htmlOpcoes(importacao.categorias.filter(c => c.tipo === 'A' || c.tipo === tipo));
    });

    $('#listaItens').html(itens.map((item, i) => htmlItem(item, i, opcoes[item.tipo])).join(''));
    itens.forEach((item, i) => $(`#listaItens [data-categoria="${i}"]`).val(item.categoriaId ? String(item.categoriaId) : ''));
    $('#resumoRevisao').text(`${itens.length} ${itens.length === 1 ? 'movimentação' : 'movimentações'} no arquivo`);
    $('#avisoDuplicados').oculto(!itens.some(item => item.duplicado));
    atualizarSelecao();
}

function htmlItem(item, i, opcoes) {
    const nome = escaparHTML(item.descricao);
    return `
        <div class="importar-item">
            <input type="checkbox" data-marcar="${i}" ${item.marcado ? 'checked' : ''} aria-label="Importar ${nome}" />
            <div class="importar-dados">
                <input type="text" data-descricao="${i}" value="${nome}" maxlength="500" aria-label="Descrição" />
                <span class="feed-meta">${formatarData(item.data)}${item.duplicado ? ` <span class="badge badge-alerta">${escaparHTML(item.duplicado)}</span>` : ''}</span>
            </div>
            <span class="feed-amount num ${classeDoTipo(item.tipo)}">${valorComSinal(item.tipo, item.valor)}</span>
            <select data-categoria="${i}" aria-label="Categoria de ${nome}">${opcoes}</select>
        </div>`;
}

// A mesma categoria vale para as outras linhas iguais que ainda estão sem.
function escolherCategoria(indice, categoriaId) {
    const escolhido = importacao.itens[indice];
    escolhido.categoriaId = categoriaId;
    importacao.itens.forEach((item, i) => {
        if (!item.categoriaId && item.tipo === escolhido.tipo && item.descricao.toLowerCase() === escolhido.descricao.toLowerCase()) {
            item.categoriaId = categoriaId;
            $(`#listaItens [data-categoria="${i}"]`).val(categoriaId ? String(categoriaId) : '');
        }
    });
    atualizarSelecao();
}

// Alguns bancos exportam com o sinal trocado.
function inverterTipos() {
    importacao.itens.forEach(item => {
        item.tipo = item.tipo === 'R' ? 'D' : 'R';
        const categoria = importacao.categorias.find(c => c.id === item.categoriaId);
        if (categoria && categoria.tipo !== 'A' && categoria.tipo !== item.tipo) {
            item.categoriaId = null;
        }
    });
    renderizar();
}

function atualizarSelecao() {
    const marcados = importacao.itens.filter(item => item.marcado);
    const semCategoria = marcados.filter(item => !item.categoriaId).length;
    $('#marcarTodos').prop('checked', marcados.length > 0 && marcados.length === importacao.itens.length);
    $('#resumoSelecao').text(semCategoria > 0
        ? `${marcados.length} para importar, ${semCategoria} sem categoria`
        : `${marcados.length} para importar`);
    $('#btnImportar').prop('disabled', marcados.length === 0 || semCategoria > 0);
}

async function importar() {
    const itens = importacao.itens.filter(item => item.marcado)
        .map(({ data, descricao, valor, tipo, identificador, categoriaId }) => ({ data, descricao, valor, tipo, identificador, categoriaId }));
    const $botao = $('#btnImportar');
    definirBotaoCarregando($botao, true, 'Importando...');
    try {
        const retorno = await Importacao_Confirmar(importacao.contaId, itens);
        importacao.itens = [];
        $('#revisao').oculto(true);
        $('#arquivo').val('');
        mostrarAlerta('#alertas', 'success', retorno.message, {
            texto: 'Ver extrato',
            onClick: () => { window.location.href = `/transacoes?contaId=${encodeURIComponent(importacao.contaId)}`; }
        });
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível importar.');
    } finally {
        definirBotaoCarregando($botao, false);
        window.scrollTo({ top: 0 });
    }
}
