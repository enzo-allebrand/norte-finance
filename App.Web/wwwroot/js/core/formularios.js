// Formulários de cadastro (carregado em todas as páginas): opções de <select>, tipo receita/despesa, gravação no
// modal e exclusão com confirmação. Convenção dos modais: alertas em #alertasModal, um botão type="submit". Página com dois modais: o segundo passa o próprio seletor em "alertas".

/* ===== Campos ===== */

// itens: [{ id, descricao }]. rotulo(item): opcional, texto da opção.
function htmlOpcoes(itens, rotulo = item => item.descricao) {
    return itens.map(item => `<option value="${item.id}">${escaparHTML(rotulo(item))}</option>`).join('');
}

function htmlOpcoesContasComSaldo(contas) {
    return htmlOpcoes(contas, c => `${c.descricao} (${formatarMoeda(c.saldoAtual)})`);
}

// Botões [data-tipo] do modal: "D" despesa, "R" receita, "A" ambos.
function marcarTipoNoModal(modal, tipo) {
    const classes = { D: 'active-expense', R: 'active-income', A: 'active' };
    $(modal).find('[data-tipo]').each(function () {
        const marcado = String($(this).data('tipo')) === tipo;
        $(this).removeClass(Object.values(classes)).toggleClass(classes[tipo], marcado).attr('aria-checked', String(marcado));
    });
}

// Preenche #categoriaId com as categorias que aceitam o tipo ("Ambos" sempre), mantendo a preferida ou a já escolhida.
// Sem nenhuma, mostra #avisoSemCategoria e bloqueia o envio. Devolve as compatíveis.
function preencherCategoriasDoTipo(modal, categorias, tipo, preferida) {
    const compativeis = categorias.filter(c => c.tipo === 'A' || c.tipo === tipo);
    const $categoria = $('#categoriaId');
    const atual = preferida || $categoria.val();

    $categoria.html(htmlOpcoes(compativeis));
    if (atual && compativeis.some(c => String(c.id) === String(atual))) {
        $categoria.val(String(atual));
    }

    const semCategoria = compativeis.length === 0;
    $categoria.oculto(semCategoria);
    $('#avisoSemCategoria').oculto(!semCategoria);
    $(modal).find('[type="submit"]').prop('disabled', semCategoria);
    return compativeis;
}

// Aviso de que a data é anterior ao saldo informado na conta: o lançamento fica só no histórico.
function textoAntesDoSaldo(conta, dataIso) {
    return conta && conta.saldoDesde && dataIso && dataIso < conta.saldoDesde
        ? `Anterior ao saldo de ${conta.descricao}, informado em ${formatarData(conta.saldoDesde)}: fica no histórico e não muda o saldo.`
        : '';
}

// Contas que podem pagar algo de fora (cartão não transfere nem paga fatura).
function contasSemCartao(contas) {
    return contas.filter(c => !c.cartao);
}

// Contas que recebem lançamento (o cofrinho só recebe e devolve dinheiro por transferência).
function contasSemCofrinho(contas) {
    return contas.filter(c => !c.cofrinho);
}

/* ===== Gravação e exclusão ===== */

// gravar(): chama a API. aoSalvar(retorno): depois de fechar o modal. erro: texto se a API não mandar mensagem.
// manterAberto: grava e deixa o modal aberto para o próximo. botao: o que mostra "Salvando..." (padrão: o de envio).
async function salvarNoModal({ modal, gravar, aoSalvar, erro, manterAberto = false, alertas = '#alertasModal', botao = '[type="submit"]' }) {
    // Já está gravando (Enter repetido, outro botão): uma vez só.
    if ($(modal).attr('data-ocupado') || !datasValidas(modal)) {
        return;
    }
    const $botao = $(modal).find(botao);
    limparAlertas(alertas);
    definirModalOcupado(modal, true);
    definirBotaoCarregando($botao, true, 'Salvando...');

    let retorno;
    try {
        retorno = await gravar();
    } catch (falha) {
        mostrarErroApi(alertas, falha, erro);
        return;
    } finally {
        definirModalOcupado(modal, false);
        definirBotaoCarregando($botao, false);
    }

    if (!manterAberto) {
        fecharModal(modal);
    }
    await aoSalvar(retorno);
}

// excluir(): chama a API. aoExcluir(retorno): recarrega a tela.
function confirmarExclusao({ titulo, mensagem, excluir, aoExcluir, erro }) {
    return confirmarAcao({
        titulo,
        mensagem,
        textoConfirmar: 'Excluir',
        aoConfirmar: async () => {
            let retorno;
            try {
                retorno = await excluir();
            } catch (falha) {
                mostrarErroApi('#alertas', falha, erro);
                return;
            }
            await aoExcluir(retorno);
        }
    });
}
