// { regras: [{ id, texto, categoriaId, categoriaDescricao }], padraoDespesaId, padraoReceitaId }
async function RegraCategoria_Listar() {
    return extrairDadosRetorno(await Get('RegraCategoria/Listar'));
}

async function RegraCategoria_Incluir(payload) {
    return Post('RegraCategoria/Incluir', payload);
}

async function RegraCategoria_Alterar(id, payload) {
    return Put(`RegraCategoria/Alterar/${encodeURIComponent(id)}`, payload);
}

async function RegraCategoria_Excluir(id) {
    return Delete(`RegraCategoria/Excluir/${encodeURIComponent(id)}`);
}

// payload: { padraoDespesaId, padraoReceitaId } (null = sem categoria padrão).
async function RegraCategoria_SalvarPadrao(payload) {
    return Put('RegraCategoria/SalvarPadrao', payload);
}
