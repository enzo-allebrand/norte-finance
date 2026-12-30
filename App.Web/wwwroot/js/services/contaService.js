async function Conta_Listar() {
    return extrairDadosRetorno(await Get('Conta/Listar'));
}

async function Conta_Incluir(payload) {
    return Post('Conta/Incluir', payload);
}

async function Conta_Alterar(id, payload) {
    return Put(`Conta/Alterar/${encodeURIComponent(id)}`, payload);
}

// saldo: o que o banco mostra agora.
async function Conta_AjustarCofrinho(id, saldo) {
    return Post(`Conta/AjustarCofrinho/${encodeURIComponent(id)}`, { saldo });
}

async function Conta_Excluir(id) {
    return Delete(`Conta/Excluir/${encodeURIComponent(id)}`);
}
