async function Orcamento_Listar() {
    return extrairDadosRetorno(await Get('Orcamento/Listar'));
}

async function Orcamento_Salvar(categoriaId, valor) {
    return Post('Orcamento/Salvar', { categoriaId, valor });
}

async function Orcamento_Excluir(id) {
    return Delete(`Orcamento/Excluir/${encodeURIComponent(id)}`);
}
