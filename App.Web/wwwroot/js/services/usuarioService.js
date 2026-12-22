// Cadastro já entra logado: o token da resposta é gravado pelo requester.js.
async function Usuario_Cadastrar(payload) {
    return extrairDadosRetorno(await Post('Usuario/Cadastrar', payload));
}

async function Usuario_Autenticado() {
    return extrairDadosRetorno(await Get('Usuario/Autenticado'));
}
