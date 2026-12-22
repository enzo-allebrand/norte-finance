async function Categoria_Listar() {
    return extrairDadosRetorno(await Get('Categoria/Listar'));
}

async function Categoria_Incluir(payload) {
    return Post('Categoria/Incluir', payload);
}

async function Categoria_Alterar(id, payload) {
    return Put(`Categoria/Alterar/${encodeURIComponent(id)}`, payload);
}

async function Categoria_Excluir(id) {
    return Delete(`Categoria/Excluir/${encodeURIComponent(id)}`);
}
