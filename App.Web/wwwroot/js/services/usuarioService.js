// Não entra logado: a sessão vem em Usuario_ConfirmarEmail, com o código enviado por e-mail.
async function Usuario_Cadastrar(payload) {
    return Post('Usuario/Cadastrar', payload);
}

// payload: { email, senha, codigo, manterConectado }. O token da resposta é gravado pelo requester.js.
async function Usuario_ConfirmarEmail(payload) {
    return Post('Usuario/ConfirmarEmail', payload);
}

async function Usuario_SolicitarRecuperacao(email) {
    return Post('Usuario/SolicitarRecuperacao', { email });
}

async function Usuario_RedefinirSenha(payload) {
    return Post('Usuario/RedefinirSenha', payload);
}

// As outras sessões são encerradas; esta recebe um token novo.
async function Usuario_AlterarSenha(senhaAtual, novaSenha, endpointAtual) {
    return Post('Usuario/AlterarSenha', { senhaAtual, novaSenha, endpointAtual });
}

async function Usuario_ConcluirPrimeiroAcesso(payload) {
    return Post('Usuario/ConcluirPrimeiroAcesso', payload);
}

async function Usuario_Autenticado() {
    return extrairDadosRetorno(await Get('Usuario/Autenticado'));
}
