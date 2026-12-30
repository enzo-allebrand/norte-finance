// Fatura do cartão, mês a mês, e pagamento. Query string: contaId.
const SITUACOES = {
    aberta: { texto: 'Aberta', classe: 'badge-transfer' },
    fechada: { texto: 'A pagar', classe: 'badge-expense' },
    paga: { texto: 'Paga', classe: 'badge-income' },
    futura: { texto: 'Futura', classe: '' }
};

const contaId = obterParametroUrl('contaId');
const sequenciaFaturas = criarSequenciaBuscas();
let fatura = null;

$(function () {
    $('#btnMesAnterior').on('click', () => mudarMes(-1));
    $('#btnMesSeguinte').on('click', () => mudarMes(1));
    $('#btnPagar').on('click', abrirPagamento);
    $('#modalPagar [data-fechar-modal]').on('click', () => fecharModal('#modalPagar'));
    $('#formPagar').on('submit', function (evento) {
        evento.preventDefault();
        pagar();
    });
    carregar(null);
});

async function carregar(mes) {
    const busca = sequenciaFaturas.proxima();
    try {
        const dados = await Fatura_Obter(contaId || 0, mes);
        if (sequenciaFaturas.ehUltima(busca)) {
            fatura = dados;
            renderizar();
        }
    } catch (erro) {
        if (sequenciaFaturas.ehUltima(busca)) {
            mostrarErroApi('#alertas', erro, 'Erro ao carregar a fatura.');
        }
    } finally {
        $('#carregando').oculto(true);
    }
}

function mudarMes(passo) {
    carregar(somarMeses(fatura.mes, passo));
}

function renderizar() {
    const situacao = SITUACOES[fatura.situacao];

    $('#nomeCartao').text(fatura.contaDescricao);
    $('#tituloFatura').text(formatarMesExtenso(fatura.mes));
    $('#totalFatura').text(formatarMoeda(fatura.total));
    $('#situacaoFatura').attr('class', `badge ${situacao.classe}`).text(situacao.texto);
    $('#datasFatura').text(`Fecha em ${formatarData(fatura.fechamento)} · vence em ${formatarData(fatura.vencimento)}`);
    $('#pagoFatura').oculto(fatura.pago <= 0).text(`Pago: ${formatarMoeda(fatura.pago)} · falta ${formatarMoeda(fatura.restante)}`);
    $('#limiteFatura').oculto(fatura.limite === null).text(`Limite disponível: ${formatarMoeda(fatura.limiteDisponivel)} de ${formatarMoeda(fatura.limite)}`);
    $('#btnPagar').prop('disabled', fatura.restante <= 0);

    $('#semCompras').oculto(fatura.lancamentos.length > 0);
    $('#listaCompras').html(fatura.lancamentos.map(t => htmlLinhaFeed({
        icone: htmlIconeTransacao(t),
        titulo: t.descricao,
        etiquetas: htmlEtiquetaParcela(t),
        meta: `${t.categoriaDescricao} · ${formatarData(t.dataTransacao)}`,
        valor: valorComSinal(t.tipo, t.valor),
        classeValor: classeDoTipo(t.tipo)
    })).join(''));
    $('#conteudoFatura').oculto(false);
}

async function abrirPagamento() {
    limparAlertas('#alertas');
    limparAlertas('#alertasModal');
    try {
        const contas = contasSemCofrinho(contasSemCartao(await Conta_Listar()));
        if (contas.length === 0) {
            mostrarAlerta('#alertas', 'warning', 'Cadastre uma conta para pagar a fatura.');
            return;
        }
        $('#contaOrigemId').html(htmlOpcoesContasComSaldo(contas));
        $('#valor').val(fatura.restante);
        $('#dataPagamento').val(hojeIso());
        abrirModal('#modalPagar');
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar as contas.');
    }
}

async function pagar() {
    await salvarNoModal({
        modal: '#modalPagar',
        gravar: () => Fatura_Pagar({
            contaId: fatura.contaId,
            contaOrigemId: numeroOuNulo($('#contaOrigemId').val()),
            valor: numeroOuNulo($('#valor').val()),
            data: $('#dataPagamento').val() || null
        }),
        aoSalvar: async retorno => {
            mostrarAlerta('#alertas', 'success', retorno.message);
            await carregar(fatura.mes);
        },
        erro: 'Não foi possível registrar o pagamento.'
    });
}
