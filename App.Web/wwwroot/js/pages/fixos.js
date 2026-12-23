// Lançamentos fixos: lista em cartões (próxima data, pausar/reativar) e formulário com prévia das datas.
const REGRA = Object.freeze({ DIA_DO_MES: 1, DIA_UTIL: 2, ULTIMO_DIA_UTIL: 3, SEMANAL: 4 });

const estadoFixos = {
    fixos: [],
    contas: [],
    categorias: [],
    editandoId: null,
    tipo: 'R'
};

let _temporizadorSimulacao = null;
const sequenciaSimulacoes = criarSequenciaBuscas();

$(function () {
    $('#btnNovo, #btnPrimeiro').on('click', () => abrirFormulario(null));
    $('#modalFixo [data-fechar-modal]').on('click', () => fecharModal('#modalFixo'));
    $('#modalFixo [data-tipo]').on('click', function () {
        definirTipo(String($(this).data('tipo')));
    });
    $('#regra').on('change', () => {
        atualizarCamposRegra();
        agendarSimulacao();
    });
    $('#diaMes, #diaUtil, #diaSemana, #dataInicio').on('input change', agendarSimulacao);
    $('#formFixo').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });

    $('#listaFixos').on('click', '[data-editar]', function () {
        abrirFormulario(estadoFixos.fixos.find(f => f.id === Number($(this).data('editar'))));
    });
    $('#listaFixos').on('click', '[data-status]', function () {
        alternarStatus(estadoFixos.fixos.find(f => f.id === Number($(this).data('status'))));
    });
    $('#listaFixos').on('click', '[data-excluir]', function () {
        solicitarExclusao(estadoFixos.fixos.find(f => f.id === Number($(this).data('excluir'))));
    });

    carregar();
});

async function carregar(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    try {
        const [fixos, contas, categorias] = await Promise.all([LancamentoFixo_Listar(), Conta_Listar(), Categoria_Listar()]);
        estadoFixos.fixos = fixos;
        estadoFixos.contas = contas;
        estadoFixos.categorias = categorias;
        renderizar();
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar os lançamentos fixos.');
    } finally {
        $('#carregando').oculto(true);
    }
}

/* ===== Lista ===== */

function renderizar() {
    const vazio = estadoFixos.fixos.length === 0;
    $('#vazio').oculto(!vazio);
    $('#listaFixos').oculto(vazio).html(estadoFixos.fixos.map(htmlFixo).join(''));
}

function htmlFixo(f) {
    const receita = f.tipo === 'R';
    const icone = receita
        ? `<span class="feed-icon feed-icon-income" aria-hidden="true">${ICONES.entrada}</span>`
        : `<span class="feed-icon feed-icon-expense" aria-hidden="true">${ICONES.saida}</span>`;

    let proxima;
    if (!f.ativo) {
        proxima = '<span>Pausado</span>';
    } else if (f.proximaOcorrencia) {
        proxima = `<span>Próximo lançamento</span><strong>${formatarData(f.proximaOcorrencia)}</strong>`;
    } else {
        proxima = '<span>Encerrado</span>';
    }

    const periodo = f.dataFim ? `${formatarData(f.dataInicio)} a ${formatarData(f.dataFim)}` : `desde ${formatarData(f.dataInicio)}`;
    const iconeStatus = f.ativo
        ? '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="6" y="4" width="4" height="16" rx="1" /><rect x="14" y="4" width="4" height="16" rx="1" /></svg>'
        : '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><polygon points="6 4 20 12 6 20 6 4" /></svg>';

    return `
        <article class="card fixo-card${f.ativo ? '' : ' fixo-pausado'}">
            <div class="fixo-card-head">
                <div class="fixo-card-titulo">
                    ${icone}
                    <div>
                        <h2>${escaparHTML(f.descricao)}</h2>
                        <span class="feed-meta">${escaparHTML(f.categoriaDescricao)} · ${escaparHTML(f.contaDescricao)}</span>
                    </div>
                </div>
                <div class="row-actions">
                    <button type="button" class="row-icon-btn" data-status="${f.id}" title="${f.ativo ? 'Pausar' : 'Reativar'}" aria-label="${f.ativo ? 'Pausar' : 'Reativar'} lançamento fixo">${iconeStatus}</button>
                    <button type="button" class="row-icon-btn" data-editar="${f.id}" title="Editar" aria-label="Editar lançamento fixo">${ICONES.editar}</button>
                    <button type="button" class="row-icon-btn row-icon-btn-danger" data-excluir="${f.id}" title="Excluir" aria-label="Excluir lançamento fixo">${ICONES.excluir}</button>
                </div>
            </div>

            <strong class="fixo-valor num ${receita ? 'positive' : 'negative'}">${receita ? '+' : '-'} ${formatarMoeda(f.valor)}</strong>

            <div class="fixo-regra">
                <span class="badge badge-fixo">${escaparHTML(f.regraDescricao)}</span>
                <span>${periodo}</span>
            </div>

            <div class="fixo-proxima">${proxima}</div>
        </article>`;
}

/* ===== Formulário ===== */

function regraSelecionada() {
    return Number($('#regra').val());
}

function diaSelecionado() {
    switch (regraSelecionada()) {
        case REGRA.DIA_DO_MES: return numeroOuNulo($('#diaMes').val());
        case REGRA.DIA_UTIL: return numeroOuNulo($('#diaUtil').val());
        case REGRA.SEMANAL: return numeroOuNulo($('#diaSemana').val());
        default: return 0;
    }
}

function atualizarCamposRegra() {
    const regra = regraSelecionada();
    $('#campoDiaMes').oculto(regra !== REGRA.DIA_DO_MES);
    $('#campoDiaUtil').oculto(regra !== REGRA.DIA_UTIL);
    $('#campoDiaSemana').oculto(regra !== REGRA.SEMANAL);
}

function definirTipo(tipo) {
    estadoFixos.tipo = tipo;
    $('#modalFixo [data-tipo="D"]').toggleClass('active-expense', tipo === 'D').attr('aria-checked', String(tipo === 'D'));
    $('#modalFixo [data-tipo="R"]').toggleClass('active-income', tipo === 'R').attr('aria-checked', String(tipo === 'R'));
    preencherCategorias();
}

function preencherCategorias(preferida) {
    const compativeis = estadoFixos.categorias.filter(c => c.tipo === 'A' || c.tipo === estadoFixos.tipo);
    const atual = preferida || $('#categoriaId').val();

    $('#categoriaId').html(compativeis.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join(''));
    if (atual && compativeis.some(c => String(c.id) === String(atual))) {
        $('#categoriaId').val(String(atual));
    } else if (!preferida && estadoFixos.tipo === 'R') {
        // Sugestão: "Salário" para receita nova.
        const salario = compativeis.find(c => c.descricao.toLowerCase().startsWith('sal'));
        if (salario) {
            $('#categoriaId').val(String(salario.id));
        }
    }

    const sem = compativeis.length === 0;
    $('#categoriaId').oculto(sem);
    $('#avisoSemCategoria').oculto(!sem);
    $('#btnSalvar').prop('disabled', sem);
}

function hojeIso() {
    return agoraParaInput().slice(0, 10);
}

function abrirFormulario(fixo) {
    limparAlertas('#alertasModal');
    const semContas = estadoFixos.contas.length === 0;
    $('#avisoSemContas').oculto(!semContas);
    $('#formFixo').oculto(semContas);

    estadoFixos.editandoId = fixo ? fixo.id : null;
    $('#tituloModalFixo').text(fixo ? 'Editar lançamento fixo' : 'Novo lançamento fixo');
    $('#btnSalvar').text(fixo ? 'Salvar' : 'Cadastrar');

    $('#contaId').html(estadoFixos.contas.map(c => `<option value="${c.id}">${escaparHTML(c.descricao)}</option>`).join(''));
    if (fixo) {
        $('#contaId').val(String(fixo.contaId));
    }

    $('#valor').val(fixo ? fixo.valor : '');
    $('#descricao').val(fixo ? fixo.descricao : '');
    $('#regra').val(String(fixo ? fixo.regra : REGRA.ULTIMO_DIA_UTIL));
    $('#diaMes').val(fixo && fixo.regra === REGRA.DIA_DO_MES ? fixo.dia : 10);
    $('#diaUtil').val(fixo && fixo.regra === REGRA.DIA_UTIL ? fixo.dia : 5);
    $('#diaSemana').val(String(fixo && fixo.regra === REGRA.SEMANAL ? fixo.dia : 1));
    $('#dataInicio').val(fixo ? fixo.dataInicio : hojeIso());
    $('#dataFim').val(fixo && fixo.dataFim ? fixo.dataFim : '');

    $('#categoriaId').empty();
    definirTipo(fixo ? fixo.tipo : 'R');
    preencherCategorias(fixo ? fixo.categoriaId : null);
    atualizarCamposRegra();
    abrirModal('#modalFixo');
    simular();
}

function agendarSimulacao() {
    clearTimeout(_temporizadorSimulacao);
    _temporizadorSimulacao = setTimeout(simular, 300);
}

async function simular() {
    const simulacao = sequenciaSimulacoes.proxima();
    const dia = diaSelecionado();
    if (dia === null) {
        $('#simulacao').html('<span class="badge">Informe o dia</span>');
        return;
    }

    try {
        const resultado = await LancamentoFixo_Simular(regraSelecionada(), dia, $('#dataInicio').val() || null);
        if (!sequenciaSimulacoes.ehUltima(simulacao)) {
            return;
        }
        const datas = resultado.proximasDatas.map(d => `<span class="badge">${formatarData(d)}</span>`).join('');
        $('#simulacao').html(datas || '<span class="badge">Sem datas</span>');
    } catch (erro) {
        if (sequenciaSimulacoes.ehUltima(simulacao)) {
            $('#simulacao').html(`<span class="badge badge-expense">${escaparHTML(extrairMensagemErro(erro, 'Regra inválida'))}</span>`);
        }
    }
}

async function salvar() {
    const payload = {
        descricao: $('#descricao').val().trim(),
        valor: numeroOuNulo($('#valor').val()),
        tipo: estadoFixos.tipo,
        contaId: numeroOuNulo($('#contaId').val()),
        categoriaId: numeroOuNulo($('#categoriaId').val()),
        regra: regraSelecionada(),
        dia: diaSelecionado(),
        dataInicio: $('#dataInicio').val() || null,
        dataFim: $('#dataFim').val() || null
    };

    if (!payload.descricao) {
        mostrarAlerta('#alertasModal', 'error', 'Informe a descrição do lançamento fixo.');
        return;
    }
    if (!payload.valor || payload.valor <= 0 || !payload.contaId || !payload.categoriaId) {
        mostrarAlerta('#alertasModal', 'error', 'Preencha valor, conta e categoria.');
        return;
    }

    const id = estadoFixos.editandoId;
    const $botao = $('#btnSalvar');
    limparAlertas('#alertasModal');
    definirModalOcupado('#modalFixo', true);
    definirBotaoCarregando($botao, true, 'Salvando...');

    try {
        const retorno = id ? await LancamentoFixo_Alterar(id, payload) : await LancamentoFixo_Incluir(payload);
        definirModalOcupado('#modalFixo', false);
        fecharModal('#modalFixo');
        mostrarAlerta('#alertas', 'success', retorno.message || 'Lançamento fixo salvo.', {
            texto: 'Ver extrato',
            onClick: () => { window.location.href = '/transacoes'; }
        });
        await carregar(true);
    } catch (erro) {
        mostrarErroApi('#alertasModal', erro, 'Não foi possível salvar o lançamento fixo.');
    } finally {
        definirModalOcupado('#modalFixo', false);
        definirBotaoCarregando($botao, false);
    }
}

async function alternarStatus(fixo) {
    if (!fixo) {
        return;
    }

    try {
        const retorno = await LancamentoFixo_AlterarStatus(fixo.id, !fixo.ativo);
        mostrarAlerta('#alertas', 'success', retorno.message);
        await carregar(true);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível alterar o lançamento fixo.');
    }
}

function solicitarExclusao(fixo) {
    if (!fixo) {
        return;
    }

    confirmarAcao({
        titulo: 'Excluir lançamento fixo',
        mensagem: `Deseja excluir "${fixo.descricao}"? Os lançamentos que ele já gerou continuam no extrato; só deixam de ser criados novos.`,
        textoConfirmar: 'Excluir',
        aoConfirmar: async () => {
            try {
                const retorno = await LancamentoFixo_Excluir(fixo.id);
                mostrarAlerta('#alertas', 'success', retorno.message);
                await carregar(true);
            } catch (erro) {
                mostrarErroApi('#alertas', erro, 'Não foi possível excluir o lançamento fixo.');
            }
        }
    });
}
