// Agenda de gastos: calendário do mês e lançamentos do dia escolhido. Query string aceita: data=aaaa-mm-dd
// (escolhe o dia), novo=1 (abre o formulário) e semGastos=1 (marca "Não tive gastos"). São os links da notificação do lembrete.
const agenda = {
    contas: [],
    categorias: [],
    mes: null,
    // "aaaa-mm-dd"
    diaSelecionado: null
};
const sequenciaMeses = criarSequenciaBuscas();

$(function () {
    const daUrl = obterParametroUrl('data');
    agenda.diaSelecionado = dataIsoValida(daUrl) ? daUrl : hojeIso();

    $('#btnMesAnterior').on('click', () => mudarMes(-1));
    $('#btnMesSeguinte').on('click', () => mudarMes(1));
    $('#btnHoje').on('click', () => irParaDia(hojeIso()));
    $('#gradeDias').on('click', '[data-dia]', function () {
        irParaDia(String($(this).data('dia')));
    });

    $('#btnNovo').on('click', () => abrirFormLancamento(null, agenda.contas, agenda.categorias, { data: agenda.diaSelecionado }));
    $('#btnSemGastos').on('click', () => definirSemGastos(!diaAtual()?.semGastos));
    $('#listaDia').on('click', '[data-editar]', function () {
        const lancamento = buscarLancamento($(this).data('editar'));
        if (lancamento) {
            abrirFormLancamento(lancamento, agenda.contas, agenda.categorias);
        }
    });
    $('#listaDia').on('click', '[data-repetir]', function () {
        const lancamento = buscarLancamento($(this).data('repetir'));
        if (lancamento) {
            repetirLancamento(lancamento, agenda.contas, agenda.categorias);
        }
    });
    $('#listaDia').on('click', '[data-excluir]', function () {
        const lancamento = buscarLancamento($(this).data('excluir'));
        if (lancamento) {
            confirmarExclusaoLancamento(lancamento, concluirAlteracao);
        }
    });

    configurarFormLancamento({ aoSalvar: concluirAlteracao });
    iniciar(consumirParametroUrl('novo') === '1', consumirParametroUrl('semGastos') === '1');
});

async function iniciar(abrirNovo, marcarSemGastos) {
    const mes = carregarMes();
    if (marcarSemGastos) {
        mes.then(() => definirSemGastos(true));
    }
    try {
        await carregarBase();
        $('#btnNovo').prop('disabled', false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar contas e categorias.');
        return;
    }

    await mes;
    if (abrirNovo && $('#modalLancamento').prop('hidden')) {
        abrirPeloLembrete();
    }
}

// O formulário cobre a tela: leva junto o "Não tive gastos", se o dia ainda aceita.
function abrirPeloLembrete() {
    const dia = diaAtual();
    const texto = agenda.diaSelecionado === hojeIso() ? 'hoje' : `em ${formatarData(agenda.diaSelecionado)}`;
    abrirFormLancamento(null, agenda.contas, agenda.categorias, {
        data: agenda.diaSelecionado,
        semGastos: dia && dia.podeMarcarSemGastos
            ? { texto: `Não tive gastos ${texto}`, aoClicar: () => definirSemGastos(true) }
            : null
    });
}

async function carregarBase() {
    [agenda.contas, agenda.categorias] = await Promise.all([Conta_Listar(), Categoria_Listar()]);
}

/* ===== Navegação ===== */

function mudarMes(passo) {
    const [ano, mes, dia] = agenda.diaSelecionado.split('-').map(Number);
    const ultimoDia = new Date(Date.UTC(ano, mes + passo, 0)).getUTCDate();
    const destino = new Date(Date.UTC(ano, mes - 1 + passo, Math.min(dia, ultimoDia))).toISOString().slice(0, 10);
    if (dataIsoValida(destino)) {
        irParaDia(destino);
    }
}

function irParaDia(data) {
    const mesmoMes = agenda.mes && agenda.diaSelecionado.slice(0, 7) === data.slice(0, 7);
    agenda.diaSelecionado = data;
    window.history.replaceState(null, '', '/agenda?data=' + data);

    if (mesmoMes) {
        renderizar();
    } else {
        carregarMes();
    }
}

async function carregarMes(silencioso) {
    const [ano, mes] = agenda.diaSelecionado.split('-').map(Number);
    $('#tituloMes').text(`${NOMES_MESES[mes - 1]} de ${ano}`);

    if (!silencioso) {
        agenda.mes = null;
        $('#carregando').oculto(false);
        $('#listaDia, #blocoSemGastos').oculto(true);
        $('#gradeDias').attr('aria-busy', 'true');
    }

    const busca = sequenciaMeses.proxima();
    try {
        const dados = await Agenda_Mes(ano, mes);
        if (!sequenciaMeses.ehUltima(busca)) {
            return;
        }
        agenda.mes = dados;
        renderizar();
    } catch (erro) {
        if (sequenciaMeses.ehUltima(busca)) {
            mostrarErroApi('#alertas', erro, 'Erro ao carregar a agenda.');
        }
    } finally {
        if (sequenciaMeses.ehUltima(busca)) {
            $('#carregando').oculto(true);
            $('#gradeDias').removeAttr('aria-busy');
        }
    }
}

/* ===== Calendário ===== */

function renderizar() {
    const mes = agenda.mes;
    $('#totalGastos').text(formatarMoeda(mes.totalGastos));
    $('#totalPrevisto').text(formatarMoeda(mes.totalPrevisto));
    $('#totalReceitas').text(formatarMoeda(mes.totalReceitas));
    $('#diasSemGastos').text(mes.diasSemGastos);
    $('#btnRelatorio').attr('href',
        '/relatorio' + montarQueryString({ dataInicio: mes.dias[0].data, dataFim: mes.dias[mes.dias.length - 1].data, semTransferencias: true }));

    const vazios = '<span></span>'.repeat(diaDaSemana(mes.dias[0].data));
    const focado = document.activeElement && document.activeElement.getAttribute('data-dia');
    $('#gradeDias').html(vazios + mes.dias.map(htmlDia).join(''));
    if (focado) {
        $(`#gradeDias [data-dia="${agenda.diaSelecionado}"]`).trigger('focus');
    }

    renderizarDia();
}

// Valor curto para caber na célula em 390 px: "45", "1,2 mil".
const _formatoCurto = new Intl.NumberFormat('pt-BR', { notation: 'compact', maximumFractionDigits: 1 });

function valorCurto(valor) {
    return valor < 1000 ? String(Math.max(1, Math.round(valor))) : _formatoCurto.format(valor);
}

function htmlDia(dia) {
    const previsto = dia.previstos.filter(p => p.tipo === 'D').reduce((soma, p) => soma + Number(p.valor), 0);
    const classes = ['agenda-celula'];
    if (dia.data === agenda.diaSelecionado) classes.push('selecionada');
    if (dia.data === agenda.mes.hoje) classes.push('hoje');

    let detalhe = '';
    const partes = [`${Number(dia.data.slice(8))}, ${NOMES_DIAS_SEMANA[diaDaSemana(dia.data)]}`];
    if (dia.totalGastos > 0) {
        detalhe = `<span class="agenda-valor num negative">${valorCurto(dia.totalGastos)}</span>`;
        partes.push(`gastos de ${formatarMoeda(dia.totalGastos)}`);
    } else if (previsto > 0) {
        detalhe = `<span class="agenda-valor num previsto">${valorCurto(previsto)}</span>`;
        partes.push(`previsto ${formatarMoeda(previsto)}`);
    } else if (dia.semGastos) {
        detalhe = '<span class="agenda-valor positive" aria-hidden="true">✓</span>';
    }
    if (dia.semGastos) partes.push('sem gastos');
    if (dia.totalReceitas > 0) partes.push(`receitas de ${formatarMoeda(dia.totalReceitas)}`);

    const ponto = dia.totalReceitas > 0 ? '<span class="agenda-ponto" aria-hidden="true"></span>' : '';
    return `
        <button type="button" class="${classes.join(' ')}" data-dia="${dia.data}" aria-label="${escaparHTML(partes.join(', '))}"
                aria-pressed="${dia.data === agenda.diaSelecionado}">
            <span class="agenda-numero">${Number(dia.data.slice(8))}${ponto}</span>
            ${detalhe}
        </button>`;
}

/* ===== Dia escolhido ===== */

function diaAtual() {
    return agenda.mes ? agenda.mes.dias.find(d => d.data === agenda.diaSelecionado) : null;
}

function buscarLancamento(id) {
    const dia = diaAtual();
    return dia ? dia.lancamentos.find(t => t.id === Number(id)) : null;
}

function renderizarDia() {
    const dia = diaAtual();
    $('#tituloDia').text(`${NOMES_DIAS_SEMANA[diaDaSemana(dia.data)]}, ${formatarData(dia.data)}`);
    $('#resumoDia').text(dia.totalGastos > 0 ? `Gastos: ${formatarMoeda(dia.totalGastos)}` : 'Nenhum gasto registrado');

    const linhas = dia.lancamentos.map(t => htmlLinhaLancamento(t, String(t.dataTransacao).slice(11, 16)))
        .concat(dia.previstos.map(htmlPrevisto));
    $('#listaDia').html(linhas.join('')).oculto(linhas.length === 0);

    $('#blocoSemGastos').oculto(!dia.semGastos && !dia.podeMarcarSemGastos);
    $('#textoSemGastos').text(dia.semGastos ? 'Você marcou este dia como sem gastos.' : 'Não gastou nada neste dia?');
    $('#btnSemGastos').text(dia.semGastos ? 'Desfazer' : 'Não tive gastos');
}

// Fixo (lançado sozinho no dia) ou conta a pagar (o usuário confirma na tela dela).
function htmlPrevisto(p) {
    const conta = Boolean(p.contaPagarId);
    return htmlLinhaFeed({
        classe: 'feed-row-previsto',
        icone: htmlIconeTransacao(p),
        titulo: p.descricao,
        href: conta ? '/contas-a-pagar' : '/fixos',
        etiquetas: conta
            ? '<span class="badge badge-expense">A pagar</span>'
            : '<span class="badge badge-fixo">Fixo</span><span class="badge">Previsto</span>',
        meta: conta ? p.categoriaDescricao : `${p.categoriaDescricao} · ${p.contaDescricao}`,
        valor: valorComSinal(p.tipo, p.valor),
        classeValor: classeDoTipo(p.tipo)
    });
}

async function definirSemGastos(marcar) {
    const dia = diaAtual();
    if (!dia || dia.semGastos === marcar) {
        return;
    }

    const $botao = $('#btnSemGastos');
    limparAlertas('#alertas');
    $botao.prop('disabled', true);
    try {
        if (!marcar) {
            await Agenda_DesmarcarSemGastos(dia.data);
        } else {
            await Agenda_MarcarSemGastos(dia.data);
        }
        await carregarMes(true);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível atualizar o dia.');
    } finally {
        $botao.prop('disabled', false);
    }
}

async function concluirAlteracao(retorno) {
    if (retorno.message) {
        mostrarAlerta('#alertas', 'success', retorno.message);
    }
    // Os saldos do formulário ficam os anteriores se esta busca falhar; a agenda mostra o próprio erro.
    await Promise.all([carregarMes(true), carregarBase().catch(() => {})]);
}
