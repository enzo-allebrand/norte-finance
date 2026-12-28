// conteudo: texto do arquivo OFX ou CSV. Não grava nada.
async function Importacao_Analisar(contaId, conteudo) {
    return extrairDadosRetorno(await Post('Importacao/Analisar', { contaId, conteudo }));
}

async function Importacao_Confirmar(contaId, itens) {
    return Post('Importacao/Confirmar', { contaId, itens });
}
