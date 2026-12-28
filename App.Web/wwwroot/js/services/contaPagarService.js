async function ContaPagar_Listar() {
    return extrairDadosRetorno(await Get('ContaPagar/Listar'));
}

async function ContaPagar_Incluir(payload) {
    return Post('ContaPagar/Incluir', payload);
}

async function ContaPagar_Alterar(id, payload) {
    return Put(`ContaPagar/Alterar/${encodeURIComponent(id)}`, payload);
}

async function ContaPagar_Excluir(id) {
    return Delete(`ContaPagar/Excluir/${encodeURIComponent(id)}`);
}

// payload: { contaId, valor, data }
async function ContaPagar_Pagar(id, payload) {
    return Post(`ContaPagar/Pagar/${encodeURIComponent(id)}`, payload);
}
