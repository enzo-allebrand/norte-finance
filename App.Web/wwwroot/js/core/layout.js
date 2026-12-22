// Shell das telas logadas (_Layout): item ativo da navegação, usuário no topo e botão Sair.
function marcarNavegacaoAtiva() {
    const caminho = (window.location.pathname || '/').toLowerCase().replace(/\/+$/, '') || '/';
    $('[data-nav-path]').each(function () {
        const alvo = String($(this).data('nav-path')).toLowerCase();
        const ativo = alvo === '/' ? caminho === '/' : caminho.startsWith(alvo);
        $(this).toggleClass('active', ativo);
        if (ativo) {
            $(this).attr('aria-current', 'page');
        }
    });

    // Celular: "Mais" fica ativo nas telas que moram no menu dele.
    const noMais = ['/categorias', '/fixos', '/relatorio'].some(alvo => caminho.startsWith(alvo));
    $('[data-nav-mais]').toggleClass('active', noMais);
}

function sair() {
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
    } catch (e) {
        // Falha de rede: o topo fica sem o nome; a tela mostra o próprio erro.
    }
}

$(function () {
    marcarNavegacaoAtiva();
    carregarUsuarioDoTopo();

    $('#btnSair, [data-sair]').on('click', sair);
    $('#btnMais').on('click', () => abrirModal('#modalMais'));
    $('#modalMais [data-fechar-modal]').on('click', () => fecharModal('#modalMais'));
});
