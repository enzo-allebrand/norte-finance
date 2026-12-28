// Tela de acesso: entrar ou criar conta (o cadastro já entra logado).
let modoAcesso = 'login';

$(function () {
    // Já tem sessão: vai direto para o início (a API confirma o token na primeira chamada).
    if (ObterToken()) {
        window.location.replace('/');
        return;
    }

    if (obterParametroUrl('sessao') === 'expirada') {
        mostrarAlerta('#alertas', 'info', 'Sua sessão expirou. Entre novamente para continuar.');
    }

    $('[data-modo]').on('click', function () {
        definirModo($(this).data('modo'));
    });

    $('#btnMostrarSenha').on('click', function () {
        const mostrar = $('#senha').attr('type') === 'password';
        $('#senha').attr('type', mostrar ? 'text' : 'password');
        $(this).attr('aria-label', mostrar ? 'Ocultar senha' : 'Mostrar senha');
        $(this).find('.icone-olho').oculto(mostrar);
        $(this).find('.icone-olho-fechado').oculto(!mostrar);
    });

    $('#formAcesso').on('submit', function (evento) {
        evento.preventDefault();
        enviar();
    });

    $('#email').trigger('focus');
});

function definirModo(modo) {
    modoAcesso = modo;
    const cadastro = modo === 'cadastro';

    $('#abaEntrar').toggleClass('active', !cadastro).attr('aria-selected', String(!cadastro));
    $('#abaCadastrar').toggleClass('active', cadastro).attr('aria-selected', String(cadastro));
    $('#campoNome').oculto(!cadastro);
    $('#campoManterConectado').oculto(cadastro);
    $('#senha').attr('autocomplete', cadastro ? 'new-password' : 'current-password');
    $('#btnEnviar').html(`<span>${cadastro ? 'Criar conta' : 'Entrar'}</span>`);
    limparAlertas('#alertas');

    (cadastro ? $('#nome') : $('#email')).trigger('focus');
}

// Só a agenda pede para voltar (guarda-sessao.js); qualquer outro valor vai para o início.
function destinoAposLogin() {
    const destino = lerArmazenado('norte_destino', 'sessionStorage');
    gravarArmazenado('norte_destino', null, 'sessionStorage');
    return /^\/agenda(\?|$)/.test(destino || '') ? destino : '/';
}

async function enviar() {
    const cadastro = modoAcesso === 'cadastro';
    const nome = $('#nome').val().trim();
    const email = $('#email').val().trim();
    const senha = $('#senha').val();

    if (cadastro && !nome) {
        mostrarAlerta('#alertas', 'error', 'Informe seu nome completo.');
        return;
    }
    if (!email || email.indexOf('@') < 0) {
        mostrarAlerta('#alertas', 'error', 'Informe um endereço de e-mail válido.');
        return;
    }
    if (!senha || senha.length < 6) {
        mostrarAlerta('#alertas', 'error', 'A senha deve ter pelo menos 6 caracteres.');
        return;
    }

    limparAlertas('#alertas');
    const $botao = $('#btnEnviar');
    definirBotaoCarregando($botao, true, cadastro ? 'Criando conta...' : 'Entrando...');

    try {
        if (cadastro) {
            await Usuario_Cadastrar({ nome, email, senha });
        } else {
            await Login_Logar({ email, senha, manterConectado: $('#manterConectado').is(':checked') });
        }
        window.location.replace(destinoAposLogin());
    } catch (erro) {
        definirBotaoCarregando($botao, false);
        mostrarAlerta('#alertas', 'error', extrairMensagemErro(erro, 'Não foi possível autenticar.'));
    }
}
