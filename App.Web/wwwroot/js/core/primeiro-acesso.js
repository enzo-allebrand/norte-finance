// Cadastro guiado do primeiro acesso (modal _ModalPrimeiroAcesso, em todas as telas logadas): contas e categorias
// de uma vez, e já abre o formulário de lançamento.
const CHAVE_PRIMEIRO_ACESSO = 'norte_pular_inicio';

// usuario: retorno de Usuario_Autenticado. "Agora não" vale até fechar o navegador.
function oferecerPrimeiroAcesso(usuario) {
    const noCadastro = ['/contas', '/categorias', '/minha-conta', '/politica-privacidade'].includes(window.location.pathname.toLowerCase());
    if (!usuario.primeiroAcesso || noCadastro || lerArmazenado(CHAVE_PRIMEIRO_ACESSO, 'sessionStorage') === String(usuario.id)) {
        return;
    }

    $('#modalPrimeiroAcesso').on('modal:fechado', () => gravarArmazenado(CHAVE_PRIMEIRO_ACESSO, String(usuario.id), 'sessionStorage'));
    abrirModal('#modalPrimeiroAcesso');
}

async function concluirPrimeiroAcesso() {
    const contas = $('#primeirasContas .primeira-conta').get()
        .map(linha => {
            const saldo = numeroOuNulo($(linha).find('[data-saldo]').val());
            return {
                descricao: $(linha).find('[data-nome]').val().trim(),
                saldoInicial: saldo ?? 0,
                // "Saldo hoje": gastos antigos lançados depois já estão nele. Sem saldo, ele é a soma dos lançamentos.
                saldoDesde: saldo === null ? null : hojeIso()
            };
        })
        .filter(c => c.descricao);
    const categorias = $('#modalPrimeiroAcesso [data-categoria]:checked').get()
        .map(campo => ({ descricao: campo.value, tipo: $(campo).data('categoria') }));

    if (contas.length === 0 || !categorias.some(c => c.tipo === 'D')) {
        mostrarAlerta('#alertasPrimeiroAcesso', 'error', 'Informe ao menos uma conta e marque uma categoria de despesa.');
        return;
    }

    await salvarNoModal({
        modal: '#modalPrimeiroAcesso',
        alertas: '#alertasPrimeiroAcesso',
        gravar: () => Usuario_ConcluirPrimeiroAcesso({ contas, categorias }),
        aoSalvar: () => { window.location.href = '/transacoes?novo=1'; },
        erro: 'Não foi possível concluir o cadastro inicial.'
    });
}

$(function () {
    $('#btnOutraConta').on('click', () => {
        const $nova = $('#primeirasContas .primeira-conta').first().clone();
        $nova.find('input').val('');
        $nova.find('[data-moeda]').each(function () { ativarCampoValor(this); });
        $('#primeirasContas').append($nova);
        $nova.find('[data-nome]').trigger('focus');
    });
    $('#modalPrimeiroAcesso [data-fechar-modal]').on('click', () => fecharModal('#modalPrimeiroAcesso'));
    $('#formPrimeiroAcesso').on('submit', evento => {
        evento.preventDefault();
        concluirPrimeiroAcesso();
    });
});
