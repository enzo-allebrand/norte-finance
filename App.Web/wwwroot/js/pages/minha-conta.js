// Minha conta: dados do cadastro e troca de senha.
$(function () {
    $('#formSenha').on('submit', function (evento) {
        evento.preventDefault();
        alterarSenha();
    });
    carregarUsuario();
});

async function carregarUsuario() {
    try {
        const usuario = await Usuario_Autenticado();
        $('#usuarioNome').text(usuario.nome);
        $('#usuarioEmail, #emailSenha').text(usuario.email).val(usuario.email);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar seus dados.');
    }
}

async function alterarSenha() {
    const nova = $('#novaSenha').val();
    if (!$('#senhaAtual').val() || nova.length < 6) {
        mostrarAlerta('#alertas', 'error', 'Informe a senha atual e uma nova com pelo menos 6 caracteres.');
        return;
    }
    if (nova !== $('#confirmacaoSenha').val()) {
        mostrarAlerta('#alertas', 'error', 'A confirmação não é igual à nova senha.');
        return;
    }

    const $botao = $('#btnAlterarSenha');
    limparAlertas('#alertas');
    definirBotaoCarregando($botao, true, 'Salvando...');
    try {
        const retorno = await Usuario_AlterarSenha($('#senhaAtual').val(), nova, lerArmazenado(CHAVE_PUSH));
        $('#formSenha')[0].reset();
        mostrarAlerta('#alertas', 'success', retorno.message);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível alterar a senha.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}
