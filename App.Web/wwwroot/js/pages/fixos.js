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
const sequenciaFixos = criarSequenciaBuscas();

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
        alternarStatus(estadoFixos.fixos.find(f => f.id === Number($(this).data('status'))), $(this));
    });
    $('#listaFixos').on('click', '[data-excluir]', function () {
        solicitarExclusao(estadoFixos.fixos.find(f => f.id === Number($(this).data('excluir'))));
    });

    carregar();
});

// Duas gravações seguidas: a lista mais antiga não pode chegar por último.
async function carregar(silencioso) {
    if (!silencioso) {
        $('#carregando').oculto(false);
    }

    const busca = sequenciaFixos.proxima();
    try {
        const [fixos, contas, categorias] = await Promise.all([LancamentoFixo_Listar(), Conta_Listar(), Categoria_Listar()]);
        if (!sequenciaFixos.ehUltima(busca)) {
            return;
        }
        estadoFixos.fixos = fixos;
        estadoFixos.contas = contasSemCofrinho(contas);
        estadoFixos.categorias = categorias;
        $('#btnNovo').prop('disabled', false);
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
                    ${htmlIconeTransacao(f)}
                    <div>
                        <h2>${escaparHTML(f.descricao)}</h2>
                        <span class="feed-meta">${escaparHTML(f.categoriaDescricao)} · ${escaparHTML(f.contaDescricao)}</span>
                    </div>
                </div>
                <div class="row-actions">
                    <button type="button" class="row-icon-btn" data-status="${f.id}" title="${f.ativo ? 'Pausar' : 'Reativar'}" aria-label="${f.ativo ? 'Pausar' : 'Reativar'} lançamento fixo">${iconeStatus}</button>
                    ${htmlBotaoEditar(f.id, 'lançamento fixo')}
                    ${htmlBotaoExcluir(f.id, 'lançamento fixo')}
                </div>
            </div>

            <strong class="fixo-valor num ${classeDoTipo(f.tipo)}">${valorComSinal(f.tipo, f.valor)}</strong>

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
    marcarTipoNoModal('#modalFixo', tipo);
    preencherCategorias();
}

function preencherCategorias(preferida) {
    const anterior = preferida || $('#categoriaId').val();
    const compativeis = preencherCategoriasDoTipo('#modalFixo', estadoFixos.categorias, estadoFixos.tipo, preferida);

    // Sugestão: "Salário" para receita nova.
    const manteve = Boolean(anterior) && $('#categoriaId').val() === String(anterior);
    if (!manteve && !preferida && estadoFixos.tipo === 'R') {
        const salario = compativeis.find(c => c.descricao.toLowerCase().startsWith('sal'));
        if (salario) {
            $('#categoriaId').val(String(salario.id));
        }
    }
}

function abrirFormulario(fixo) {
    limparAlertas('#alertasModal');
    const semContas = estadoFixos.contas.length === 0;
    $('#avisoSemContas').oculto(!semContas);
    $('#formFixo').oculto(semContas);

    estadoFixos.editandoId = fixo ? fixo.id : null;
    $('#tituloModalFixo').text(fixo ? 'Editar lançamento fixo' : 'Novo lançamento fixo');
    $('#btnSalvar').text(fixo ? 'Salvar' : 'Cadastrar');

    $('#contaId').html(htmlOpcoes(estadoFixos.contas));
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
    await salvarNoModal({
        modal: '#modalFixo',
        gravar: () => id ? LancamentoFixo_Alterar(id, payload) : LancamentoFixo_Incluir(payload),
        aoSalvar: retorno => concluirAlteracao(retorno, {
            texto: 'Ver extrato',
            onClick: () => { window.location.href = '/transacoes'; }
        }),
        erro: 'Não foi possível salvar o lançamento fixo.'
    });
}

async function alternarStatus(fixo, $botao) {
    if (!fixo) {
        return;
    }

    $botao.prop('disabled', true);
    try {
        const retorno = await LancamentoFixo_AlterarStatus(fixo.id, !fixo.ativo);
        await concluirAlteracao(retorno);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível alterar o lançamento fixo.');
    } finally {
        $botao.prop('disabled', false);
    }
}

function solicitarExclusao(fixo) {
    if (!fixo) {
        return;
    }

    confirmarExclusao({
        titulo: 'Excluir lançamento fixo',
        mensagem: `Deseja excluir "${fixo.descricao}"? Os lançamentos que ele já gerou continuam no extrato; só deixam de ser criados novos.`,
        excluir: () => LancamentoFixo_Excluir(fixo.id),
        aoExcluir: retorno => concluirAlteracao(retorno),
        erro: 'Não foi possível excluir o lançamento fixo.'
    });
}

async function concluirAlteracao(retorno, acao) {
    mostrarAlerta('#alertas', 'success', retorno.message, acao);
    await carregar(true);
}
