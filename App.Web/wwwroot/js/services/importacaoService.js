// conteudo: texto do arquivo OFX ou CSV. Não grava nada.
async function Importacao_Analisar(contaId, conteudo, inverter) {
    return extrairDadosRetorno(await Post('Importacao/Analisar', { contaId, conteudo, inverter }));
}

async function Importacao_Confirmar(contaId, itens) {
    return Post('Importacao/Confirmar', { contaId, itens });
}
