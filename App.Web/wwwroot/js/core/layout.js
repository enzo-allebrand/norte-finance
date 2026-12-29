// Shell das telas logadas (_Layout): item ativo da navegação, usuário no topo e botão Sair.
function marcarNavegacaoAtiva() {
    const caminho = (window.location.pathname || '/').toLowerCase().replace(/\/+$/, '') || '/';
    $('[data-nav-path]').each(function () {
        const alvo = String($(this).data('nav-path')).toLowerCase();
        const ativo = caminho === alvo || (alvo !== '/' && caminho.startsWith(alvo + '/'));
        $(this).toggleClass('active', ativo);
        if (ativo) {
            $(this).attr('aria-current', 'page');
        }
    });

    // "Mais" fica ativo nas telas que moram no menu dele (no computador, menos as que estão no topo).
    $('.bottom-nav [data-nav-mais]').toggleClass('active', $('#modalMais .active').length > 0);
    $('.topnav [data-nav-mais]').toggleClass('active', $('#modalMais .active:not(.so-celular)').length > 0);
}

// O aparelho deixa de receber os lembretes desta conta antes de o token ser apagado.
async function sair() {
    $('#btnSair, [data-sair]').prop('disabled', true);
    await desinscreverAoSair();
    LimparSessao();
    window.location.replace('/login');
}

// Também confirma que o token vale (401 -> requester.js volta para o login) e renova a sessão.
async function carregarUsuarioDoTopo() {
    try {
        const usuario = await Usuario_Autenticado();
        $('#userAvatar').text(iniciais(usuario.nome));
        $('#userFirstName').text(primeiroNome(usuario.nome));
        $('#userPill').attr('title', `${usuario.nome} (${usuario.email})`).oculto(false);
        oferecerPrimeiroAcesso(usuario);
    } catch (e) {
        // Falha de rede: o topo fica sem o nome; a tela mostra o próprio erro.
    }
}

$(function () {
    marcarNavegacaoAtiva();
    carregarUsuarioDoTopo();
    renovarInscricaoSePerdida();

    $('#btnSair, [data-sair]').on('click', sair);
    // Extrato e agenda têm o formulário na própria página (a agenda usa o dia escolhido).
    $('#btnLancar').on('click', evento => {
        if ($('#modalLancamento').length > 0) {
            evento.preventDefault();
            document.getElementById('btnNovo').click();
        }
    });
    $('[data-nav-mais]').on('click', () => abrirModal('#modalMais'));
    $('#modalMais [data-fechar-modal]').on('click', () => fecharModal('#modalMais'));
});
