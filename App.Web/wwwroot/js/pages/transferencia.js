// Transferência entre contas: mostra o impacto nos saldos antes de confirmar. Query string aceita: id (edita a já registrada),
// origem e destino (contas já escolhidas).
// null = nova.
let transferenciaAtual = null;
let contasTransferencia = [];
let categoriasTransferencia = [];
// Fora da tela: mantém a ordem do dia no extrato.
let horaTransferencia = '';

$(function () {
    const agora = agoraParaInput();
    $('#dataTransacao').val(agora.slice(0, 10));
    horaTransferencia = agora.slice(11);

    $('#btnInverter').on('click', function () {
        const destino = contaPorId($('#contaDestinoId').val());
        if (destino && destino.cartao) {
            mostrarAlerta('#alertas', 'warning', 'Não é possível transferir a partir de um cartão de crédito.');
            return;
        }
        const origem = $('#contaOrigemId').val();
        $('#contaOrigemId').val($('#contaDestinoId').val());
        $('#contaDestinoId').val(origem);
        atualizarImpacto();
    });

    $('#btnDetalhes').on('click', () => mostrarDetalhes($('#detalhes').prop('hidden')));

    $('#contaOrigemId, #contaDestinoId').on('change', atualizarImpacto);
    $('#valor').on('input', atualizarImpacto);
    $('#dataTransacao').on('change', atualizarImpacto);

    $('#formTransferencia').on('submit', function (evento) {
        evento.preventDefault();
        transferir();
    });

    const id = obterParametroUrl('id');
    if (id) {
        carregarTransferencia(id);
    } else {
        carregarDados();
    }
});

function mostrarDetalhes(abrir) {
    $('#detalhes').oculto(!abrir);
    $('#btnDetalhes').attr('aria-expanded', String(abrir));
    $('#btnDetalhes .seta-abrir').oculto(abrir);
    $('#btnDetalhes .seta-fechar').oculto(!abrir);
    $('#rotuloDetalhes').text(abrir ? 'Ocultar detalhes' : 'Mais opções (descrição, categoria, data)');
}

async function carregarTransferencia(id) {
    $('#tituloTransferencia').text('Editar transferência');
    $('#subtituloTransferencia').text('A saída e a entrada mudam juntas');
    $('#btnTransferir').text('Salvar alterações');
    document.title = document.title.replace('Transferir', 'Editar transferência');
    try {
        transferenciaAtual = await Transacao_Transferencia(id);
    } catch (erro) {
        $('#carregando').oculto(true);
        mostrarErroApi('#alertas', erro, 'Não foi possível carregar a transferência.');
        return;
    }

    const t = transferenciaAtual;
    $('#valor').val(t.valor);
    $('#descricao').val(t.descricao);
    $('#dataTransacao').val(t.dataTransacao.slice(0, 10));
    horaTransferencia = t.dataTransacao.slice(11, 16);
    mostrarDetalhes(true);
    await carregarDados();
}

async function carregarDados(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    try {
        const [contas, categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
        contasTransferencia = contas;
        categoriasTransferencia = categorias;
        renderizarFormulario();
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas e categorias.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function renderizarFormulario() {
    // Cartão não é origem; como destino, é o pagamento da fatura.
    const origens = contasSemCartao(contasTransferencia);
    const poucas = contasTransferencia.length < 2 || origens.length === 0;
    $('#poucasContas').oculto(!poucas);
    $('#cartaoTransferencia').oculto(poucas);
    if (poucas) {
        return;
    }

    const pedida = (chave, lista) => (lista.find(c => String(c.id) === obterParametroUrl(chave)) || {}).id;
    const atual = transferenciaAtual || { contaOrigemId: pedida('origem', origens), contaDestinoId: pedida('destino', contasTransferencia) };
    const origem = $('#contaOrigemId').val() || atual.contaOrigemId
        || (origens.find(c => c.id !== atual.contaDestinoId) || origens[0]).id;
    const destino = $('#contaDestinoId').val() || atual.contaDestinoId || contasTransferencia.find(c => c.id !== Number(origem)).id;
    $('#contaOrigemId').html(htmlOpcoesContasComSaldo(origens)).val(String(origem));
    $('#contaDestinoId').html(htmlOpcoesContasComSaldo(contasTransferencia)).val(String(destino));

    // Categorias "Ambos" (a de transferência é uma delas) e a já usada nesta; sem nenhuma, todas.
    const mistas = categoriasTransferencia.filter(c => c.tipo === 'A' || c.id === atual.categoriaId);
    const compativeis = mistas.length > 0 ? mistas : categoriasTransferencia;
    const categoriaAtual = $('#categoriaId').val()
        || atual.categoriaId
        || (categoriasTransferencia.find(c => c.tipo === 'A' && c.descricao.toLowerCase().startsWith('transfer')) || {}).id
        || '';
    $('#categoriaId')
        .html('<option value="">Automática</option>' + htmlOpcoes(compativeis))
        .val(String(categoriaAtual));

    atualizarImpacto();
}

function contaPorId(id) {
    return contasTransferencia.find(c => String(c.id) === String(id));
}

function valorNumerico() {
    const v = numeroOuNulo($('#valor').val());
    return v !== null && v > 0 ? v : 0;
}

// Quanto uma transferência com esta data muda o saldo atual da conta: antes do saldo informado ou no futuro, nada
// (no cartão, o futuro já conta).
function efeitoNoSaldo(conta, dataIso, valor) {
    const antes = conta.saldoDesde && dataIso < conta.saldoDesde;
    const futuro = !conta.cartao && dataIso > hojeIso();
    return antes || futuro ? 0 : valor;
}

// O que a transferência em edição já fez no saldo desta conta (saída negativa, entrada positiva).
function efeitoJaAplicado(conta) {
    const t = transferenciaAtual;
    const sinal = !t ? 0 : t.contaOrigemId === conta.id ? -1 : t.contaDestinoId === conta.id ? 1 : 0;
    return sinal === 0 ? 0 : sinal * efeitoNoSaldo(conta, t.dataTransacao.slice(0, 10), Number(t.valor));
}

function atualizarImpacto() {
    const origem = contaPorId($('#contaOrigemId').val());
    const destino = contaPorId($('#contaDestinoId').val());
    const valor = valorNumerico();
    const mostrar = Boolean(origem && destino && origem.id !== destino.id && valor > 0);

    $('#impacto').oculto(!mostrar);
    if (!mostrar) {
        $('#avisoNegativo').oculto(true);
        return;
    }

    const data = $('#dataTransacao').val() || hojeIso();
    const origemDepois = Number(origem.saldoAtual) - efeitoJaAplicado(origem) - efeitoNoSaldo(origem, data, valor);
    const destinoDepois = Number(destino.saldoAtual) - efeitoJaAplicado(destino) + efeitoNoSaldo(destino, data, valor);

    $('#impactoOrigemNome').text(origem.descricao);
    $('#impactoOrigemAtual').text(formatarMoeda(origem.saldoAtual));
    $('#impactoOrigemDepois').text(formatarMoeda(origemDepois)).toggleClass('negative', origemDepois < 0);
    $('#impactoDestinoNome').text(destino.descricao);
    $('#impactoDestinoAtual').text(formatarMoeda(destino.saldoAtual));
    $('#impactoDestinoDepois').text(formatarMoeda(destinoDepois));

    $('#avisoNegativo').oculto(origemDepois >= 0);
    $('#avisoNegativoTexto').text(`O saldo de ${origem.descricao} ficará negativo após esta transferência.`);
}

async function transferir() {
    if (!datasValidas('#detalhes')) {
        return;
    }
    const contaOrigemId = numeroOuNulo($('#contaOrigemId').val());
    const contaDestinoId = numeroOuNulo($('#contaDestinoId').val());
    const valor = valorNumerico();

    if (!contaOrigemId || !contaDestinoId || valor <= 0) {
        mostrarAlerta('#alertas', 'error', 'Selecione as contas de origem e destino e informe um valor válido.');
        return;
    }
    if (contaOrigemId === contaDestinoId) {
        mostrarAlerta('#alertas', 'error', 'As contas de origem e destino devem ser diferentes.');
        return;
    }

    const payload = {
        contaOrigemId,
        contaDestinoId,
        categoriaId: numeroOuNulo($('#categoriaId').val()),
        valor,
        descricao: $('#descricao').val().trim() || 'Transferência entre contas',
        dataTransacao: dataHoraParaApi($('#dataTransacao').val(), horaTransferencia)
    };

    limparAlertas('#alertas');
    const $botao = $('#btnTransferir');
    definirBotaoCarregando($botao, true, transferenciaAtual ? 'Salvando...' : 'Transferindo...');

    try {
        const editando = transferenciaAtual;
        const retorno = await (editando
            ? Transacao_AlterarTransferencia(editando.transferenciaId, payload)
            : Transacao_Transferir(payload));
        if (editando) {
            // O impacto passa a contar a partir do que acabou de ser salvo.
            transferenciaAtual = {
                ...editando,
                ...payload,
                categoriaId: payload.categoriaId || editando.categoriaId,
                dataTransacao: payload.dataTransacao || editando.dataTransacao
            };
        } else {
            $('#valor').val('');
        }
        mostrarAlerta('#alertas', 'success', retorno.message, {
            texto: 'Ver extrato',
            onClick: () => { window.location.href = '/transacoes'; }
        });
        await carregarDados(true);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, transferenciaAtual ? 'Não foi possível salvar a transferência.' : 'Não foi possível realizar a transferência.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}
