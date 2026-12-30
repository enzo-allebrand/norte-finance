// Importação do extrato do banco: lê o arquivo aqui, a API interpreta, o usuário confere e só então grava.
const TAMANHO_MAXIMO = 2 * 1024 * 1024;
const CHAVE_BANCO = 'norte_banco_extrato';

const importacao = {
    contas: [],
    categorias: [],
    bancos: [],
    contaId: null,
    banco: null,
    conteudo: '',
    invertido: false,
    ocupado: false,
    // Itens da API + marcado (importar ou não).
    itens: []
};

$(function () {
    $('#formArquivo').on('submit', function (evento) {
        evento.preventDefault();
        analisar();
    });
    $('#banco').on('change', mostrarInstrucao);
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
        escolherCategoria(Number($(this).data('categoria')), this.value);
    });
    $('#listaItens').on('change', '[data-descricao]', function () {
        importacao.itens[Number($(this).data('descricao'))].descricao = this.value.trim();
    });

    configurarFormRegra(async (retorno, regra) => {
        mostrarAlerta('#alertas', 'success', retorno.message);
        aplicarRegra(regra);
    });
    $('#listaItens').on('click', '[data-regra]', function () {
        const item = importacao.itens[Number($(this).data('regra'))];
        abrirFormRegra({ texto: item.descricao, categoriaId: item.categoriaId },
            importacao.categorias.filter(c => c.tipo === 'A' || c.tipo === item.tipo));
    });

    carregarBase();
});

async function carregarBase() {
    try {
        [importacao.contas, importacao.categorias, importacao.bancos] = await Promise.all([Conta_Listar(), Categoria_Listar(), Importacao_Bancos()]);
        importacao.contas = contasSemCofrinho(importacao.contas);
        $('#contaId').html(htmlOpcoes(importacao.contas));
        $('#banco').html(htmlOpcoes(importacao.bancos, b => b.nome));
        const ultimo = lerArmazenado(CHAVE_BANCO);
        if (importacao.bancos.some(b => String(b.id) === ultimo)) {
            $('#banco').val(ultimo);
        }
        mostrarInstrucao();
        if (importacao.contas.length === 0 || importacao.categorias.length === 0) {
            mostrarAlerta('#alertas', 'warning', 'Cadastre uma conta e as categorias antes de importar.');
            return;
        }
        $('#btnAnalisar').prop('disabled', false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas e categorias.');
    }
}

function mostrarInstrucao() {
    const banco = importacao.bancos.find(b => String(b.id) === $('#banco').val());
    $('#instrucaoBanco').text(banco ? banco.instrucao : '');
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
    bloquearImportacao(true);
    definirBotaoCarregando($botao, true, 'Lendo...');
    try {
        importacao.contaId = numeroOuNulo($('#contaId').val());
        importacao.banco = numeroOuNulo($('#banco').val());
        importacao.conteudo = await lerArquivo(arquivo);
        importacao.invertido = false;
        await buscarItens();
        gravarArmazenado(CHAVE_BANCO, String(importacao.banco));
        renderizar();
        $('#revisao').oculto(false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível ler o arquivo.');
    } finally {
        definirBotaoCarregando($botao, false);
        bloquearImportacao(false);
        atualizarSelecao();
    }
}

// Uma operação por vez: outro arquivo ou a inversão no meio da importação trocaria a conta ou os itens.
function bloquearImportacao(bloquear) {
    importacao.ocupado = bloquear;
    $('#btnAnalisar, #btnInverter, #btnImportar').prop('disabled', bloquear);
}

async function buscarItens() {
    const analise = await Importacao_Analisar(importacao.contaId, importacao.banco, importacao.conteudo, importacao.invertido);
    importacao.itens = analise.itens.map(item => ({ ...item, marcado: !item.duplicado }));
}

/* ===== Conferência ===== */

function renderizar() {
    const itens = importacao.itens;
    const opcoes = {};
    ['R', 'D'].forEach(tipo => {
        opcoes[tipo] = '<option value="">Escolha a categoria</option>'
            + htmlOpcoesFatura(tipo)
            + htmlOpcoes(importacao.categorias.filter(c => c.tipo === 'A' || c.tipo === tipo));
    });

    $('#listaItens').html(itens.map((item, i) => htmlItem(item, i, opcoes[item.tipo])).join(''));
    itens.forEach((item, i) => $(`#listaItens [data-categoria="${i}"]`).val(valorEscolhido(item)));
    $('#resumoRevisao').text(`${itens.length} ${itens.length === 1 ? 'movimentação' : 'movimentações'} no arquivo`);
    const conta = importacao.contas.find(c => c.id === importacao.contaId);
    const anteriores = itens.filter(item => textoAntesDoSaldo(conta, item.data)).length;
    $('#avisoSaldo').oculto(anteriores === 0).text(anteriores === 0 ? '' : `${anteriores} antes de ${formatarData(conta.saldoDesde)}, data do saldo da conta: ${anteriores === 1 ? 'entra' : 'entram'} só no histórico, sem mudar o saldo.`);
    $('#avisoDuplicados').oculto(!itens.some(item => item.duplicado));
    atualizarSelecao();
}

// Pagamento de fatura não é gasto nem receita: vira transferência entre a conta e o cartão ("t" + id da outra ponta).
function htmlOpcoesFatura(tipo) {
    const daImportacao = importacao.contas.find(c => c.id === importacao.contaId);
    if (!daImportacao || tipo !== (daImportacao.cartao ? 'R' : 'D')) {
        return '';
    }
    return importacao.contas.filter(c => c.cartao !== daImportacao.cartao)
        .map(c => `<option value="t${c.id}">${escaparHTML(daImportacao.cartao ? `Fatura paga com ${c.descricao}` : `Fatura do cartão ${c.descricao}`)}</option>`)
        .join('');
}

function valorEscolhido(item) {
    return item.transferenciaContaId ? `t${item.transferenciaContaId}` : String(item.categoriaId || '');
}

function htmlItem(item, i, opcoes) {
    const nome = escaparHTML(item.descricao);
    return `
        <div class="importar-item">
            <input type="checkbox" data-marcar="${i}" ${item.marcado ? 'checked' : ''} aria-label="Importar ${nome}" />
            <div class="importar-dados">
                <input type="text" data-descricao="${i}" value="${nome}" maxlength="500" aria-label="Descrição" />
                <span class="feed-meta">${formatarData(item.data)}${item.detalhe ? ` · ${escaparHTML(item.detalhe)}` : ''}${item.duplicado ? ` <span class="badge badge-alerta">${escaparHTML(item.duplicado)}</span>` : ''}${item.categoriaPadrao ? ' <span class="badge">Categoria padrão</span>' : ''}</span>
                <button type="button" class="link-action link-botao" data-regra="${i}" aria-label="Criar regra para ${nome}">Criar regra</button>
            </div>
            <span class="feed-amount num ${classeDoTipo(item.tipo)}">${valorComSinal(item.tipo, item.valor)}</span>
            <select data-categoria="${i}" aria-label="Categoria de ${nome}">${opcoes}</select>
        </div>`;
}

// A mesma categoria vale para as outras linhas iguais que ainda estão sem.
function escolherCategoria(indice, valor) {
    const escolhido = importacao.itens[indice];
    const escolha = valor.startsWith('t')
        ? { categoriaId: null, transferenciaContaId: Number(valor.slice(1)) }
        : { categoriaId: numeroOuNulo(valor), transferenciaContaId: null };
    Object.assign(escolhido, escolha, { categoriaPadrao: false });
    importacao.itens.forEach((item, i) => {
        if (!valorEscolhido(item) && item.tipo === escolhido.tipo && item.descricao.toLowerCase() === escolhido.descricao.toLowerCase()) {
            Object.assign(item, escolha);
            $(`#listaItens [data-categoria="${i}"]`).val(valor);
        }
    });
    atualizarSelecao();
}

// Mesma comparação da API: sem acento e sem diferença de maiúscula.
function normalizarTexto(texto) {
    return texto.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase().trim();
}

// Regra criada na conferência: vale já para as linhas da tela, sem perder o que foi editado.
function aplicarRegra({ texto, categoriaId }) {
    const categoria = importacao.categorias.find(c => c.id === categoriaId);
    const procurado = normalizarTexto(texto);
    importacao.itens.forEach(item => {
        if (!item.transferenciaContaId && (categoria.tipo === 'A' || categoria.tipo === item.tipo) && normalizarTexto(item.descricao).includes(procurado)) {
            Object.assign(item, { categoriaId, categoriaPadrao: false });
        }
    });
    renderizar();
}

// Alguns bancos exportam com o sinal trocado. A API analisa de novo: os repetidos e as categorias dependem do tipo.
async function inverterTipos() {
    const $botao = $('#btnInverter');
    const descricoes = importacao.itens.map(item => item.descricao);
    limparAlertas('#alertas');
    bloquearImportacao(true);
    definirBotaoCarregando($botao, true, 'Invertendo...');
    importacao.invertido = !importacao.invertido;
    try {
        await buscarItens();
        importacao.itens.forEach((item, i) => { item.descricao = descricoes[i]; });
    } catch (erro) {
        importacao.invertido = !importacao.invertido;
        mostrarErroApi('#alertas', erro, 'Não foi possível inverter.');
    } finally {
        definirBotaoCarregando($botao, false);
        bloquearImportacao(false);
        renderizar();
    }
}

function atualizarSelecao() {
    const marcados = importacao.itens.filter(item => item.marcado);
    const semCategoria = marcados.filter(item => !valorEscolhido(item)).length;
    $('#marcarTodos').prop('checked', marcados.length > 0 && marcados.length === importacao.itens.length);
    $('#resumoSelecao').text(semCategoria > 0
        ? `${marcados.length} para importar, ${semCategoria} sem categoria`
        : `${marcados.length} para importar`);
    $('#btnImportar').prop('disabled', importacao.ocupado || marcados.length === 0 || semCategoria > 0);
}

async function importar() {
    const itens = importacao.itens.filter(item => item.marcado)
        .map(({ data, hora, descricao, valor, tipo, identificador, categoriaId, transferenciaContaId }) =>
            ({ data, hora, descricao, valor, tipo, identificador, categoriaId, transferenciaContaId }));
    const $botao = $('#btnImportar');
    bloquearImportacao(true);
    definirBotaoCarregando($botao, true, 'Importando...');
    try {
        const retorno = await Importacao_Confirmar(importacao.contaId, itens);
        importacao.itens = [];
        importacao.conteudo = '';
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
        bloquearImportacao(false);
        atualizarSelecao();
        window.scrollTo({ top: 0 });
    }
}
