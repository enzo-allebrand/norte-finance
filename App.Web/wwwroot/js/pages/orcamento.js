// Limites mensais por categoria, com o gasto do mês atual.
let limites = [];
let categoriasLimite = [];
const sequenciaLimites = criarSequenciaBuscas();

$(function () {
    $('#btnNovo').on('click', () => abrirFormulario(null));
    $('#modalLimite [data-fechar-modal]').on('click', () => fecharModal('#modalLimite'));
    $('#formLimite').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });
    $('#listaLimites').on('click', '[data-editar]', function () {
        abrirFormulario(limites.find(o => o.id === Number($(this).data('editar'))));
    });
    $('#listaLimites').on('click', '[data-excluir]', function () {
        solicitarExclusao(limites.find(o => o.id === Number($(this).data('excluir'))));
    });
    carregar();
});

// Duas gravações seguidas: a lista mais antiga não pode chegar por último.
async function carregar() {
    const busca = sequenciaLimites.proxima();
    try {
        const dados = await Promise.all([Orcamento_Listar(), Categoria_Listar()]);
        if (!sequenciaLimites.ehUltima(busca)) {
            return;
        }
        [limites, categoriasLimite] = dados;
        $('#btnNovo').prop('disabled', false);
        $('#semLimites').oculto(limites.length > 0);
        $('#listaLimites').html(limites.map(htmlLimite).join(''));
        $('#cartaoLimites').oculto(false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar os limites.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function htmlLimite(o) {
    const resta = Number(o.valor) - Number(o.gasto);
    return `
        <div class="limite-linha">
            <div class="limite-topo">
                <strong>${escaparHTML(o.categoriaDescricao)}</strong>
                <div class="row-actions">${htmlBotaoEditar(o.id, 'limite')}${htmlBotaoExcluir(o.id, 'limite')}</div>
            </div>
            ${htmlBarraLimite(o)}
            <div class="limite-topo muted num">
                <span>${formatarMoeda(o.gasto)} de ${formatarMoeda(o.valor)} (${formatarPercentual(o.percentual)})</span>
                <span>${resta >= 0 ? `Resta ${formatarMoeda(resta)}` : `Passou ${formatarMoeda(-resta)}`}</span>
            </div>
        </div>`;
}

function abrirFormulario(limite) {
    limparAlertas('#alertasModal');
    $('#categoriaId').prop('disabled', Boolean(limite));
    // Categoria que já tem limite não aparece como nova.
    const disponiveis = limite ? categoriasLimite : categoriasLimite.filter(c => !limites.some(o => o.categoriaId === c.id));
    preencherCategoriasDoTipo('#modalLimite', disponiveis, 'D', limite && limite.categoriaId);
    $('#valor').val(limite ? limite.valor : '');
    abrirModal('#modalLimite');
}

async function salvar() {
    const valor = numeroOuNulo($('#valor').val());
    if (!valor || valor <= 0) {
        mostrarAlerta('#alertasModal', 'error', 'Informe um limite maior que zero.');
        return;
    }
    await salvarNoModal({
        modal: '#modalLimite',
        gravar: () => Orcamento_Salvar(numeroOuNulo($('#categoriaId').val()), valor),
        aoSalvar: concluirAlteracao,
        erro: 'Não foi possível salvar o limite.'
    });
}

function solicitarExclusao(limite) {
    if (!limite) {
        return;
    }
    confirmarExclusao({
        titulo: 'Remover limite',
        mensagem: `Deseja remover o limite de "${limite.categoriaDescricao}"? Os lançamentos não mudam.`,
        excluir: () => Orcamento_Excluir(limite.id),
        aoExcluir: concluirAlteracao,
        erro: 'Não foi possível remover o limite.'
    });
}

async function concluirAlteracao(retorno) {
    mostrarAlerta('#alertas', 'success', retorno.message);
    await carregar();
}
