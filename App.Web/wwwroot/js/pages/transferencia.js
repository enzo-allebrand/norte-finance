// Transferência entre contas: mostra o impacto nos saldos antes de confirmar.
let contasTransferencia = [];
let categoriasTransferencia = [];

$(function () {
    $('#dataTransacao').val(agoraParaInput());

    $('#btnInverter').on('click', function () {
        const origem = $('#contaOrigemId').val();
        $('#contaOrigemId').val($('#contaDestinoId').val());
        $('#contaDestinoId').val(origem);
        atualizarImpacto();
    });

    $('#btnDetalhes').on('click', function () {
        const abrir = $('#detalhes').prop('hidden');
        $('#detalhes').oculto(!abrir);
        $(this).attr('aria-expanded', String(abrir));
        $(this).find('.seta-abrir').oculto(abrir);
        $(this).find('.seta-fechar').oculto(!abrir);
        $('#rotuloDetalhes').text(abrir ? 'Ocultar detalhes' : 'Mais opções (descrição, categoria, data)');
    });

    $('#contaOrigemId, #contaDestinoId').on('change', atualizarImpacto);
    $('#valor').on('input', atualizarImpacto);

    $('#formTransferencia').on('submit', function (evento) {
        evento.preventDefault();
        transferir();
    });

    carregarDados();
});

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
    const poucas = contasTransferencia.length < 2;
    $('#poucasContas').oculto(!poucas);
    $('#cartaoTransferencia').oculto(poucas);
    if (poucas) {
        return;
    }

    const origem = $('#contaOrigemId').val() || contasTransferencia[0].id;
    const destino = $('#contaDestinoId').val() || contasTransferencia[1].id;
    const opcoes = contasTransferencia
        .map(c => `<option value="${c.id}">${escaparHTML(c.descricao)} (${escaparHTML(formatarMoeda(c.saldoAtual))})</option>`)
        .join('');
    $('#contaOrigemId').html(opcoes).val(String(origem));
    $('#contaDestinoId').html(opcoes).val(String(destino));

    // Categorias "Ambos" (a de transferência é uma delas); sem nenhuma, todas.
    const mistas = categoriasTransferencia.filter(c => c.tipo === 'A');
    const compativeis = mistas.length > 0 ? mistas : categoriasTransferencia;
    const categoriaAtual = $('#categoriaId').val()
        || (categoriasTransferencia.find(c => c.tipo === 'A' && c.descricao.toLowerCase().startsWith('transfer')) || {}).id
        || '';
    $('#categoriaId')
        .html('<option value="">Automática</option>' + compativeis.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join(''))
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

    const origemDepois = Number(origem.saldoAtual) - valor;
    const destinoDepois = Number(destino.saldoAtual) + valor;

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
        dataTransacao: dataHoraInputParaApi($('#dataTransacao').val())
    };

    limparAlertas('#alertas');
    const $botao = $('#btnTransferir');
    definirBotaoCarregando($botao, true, 'Transferindo...');

    try {
        const retorno = await Transacao_Transferir(payload);
        $('#valor').val('');
        mostrarAlerta('#alertas', 'success', retorno.message || 'Transferência registrada com sucesso.', {
            texto: 'Ver extrato',
            onClick: () => { window.location.href = '/transacoes'; }
        });
        await carregarDados(true);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível realizar a transferência.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}
