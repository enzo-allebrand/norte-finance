// [{ id, nome, instrucao }]: um por layout de extrato que a API sabe ler.
async function Importacao_Bancos() {
    return extrairDadosRetorno(await Get('Importacao/Bancos'));
}

// conteudo: texto do arquivo. Não grava nada.
async function Importacao_Analisar(contaId, banco, conteudo, inverter) {
    return extrairDadosRetorno(await Post('Importacao/Analisar', { contaId, banco, conteudo, inverter }));
}

async function Importacao_Confirmar(contaId, itens) {
    return Post('Importacao/Confirmar', { contaId, itens });
}
