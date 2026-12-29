// Devolve uma página { itens, quantidade, totalReceitas, totalDespesas }; os totais são do filtro inteiro.
// filtro: { contaId, categoriaId, tipo ("R"/"D"), dataInicio, dataFim ("aaaa-mm-dd"), busca }. Vazios são omitidos.
async function Transacao_Listar(filtro, pagina = 1, tamanho = 50) {
    return extrairDadosRetorno(await Get('Transacao/Listar' + montarQueryString({ ...filtro, pagina, tamanho })));
}

// [{ descricao, tipo, categoriaId, contaId }], da mais recente para a mais antiga.
async function Transacao_Sugestoes() {
    return extrairDadosRetorno(await Get('Transacao/Sugestoes'));
}

async function Transacao_Incluir(payload) {
    return Post('Transacao/Incluir', payload);
}

async function Transacao_Alterar(id, payload) {
    return Put(`Transacao/Alterar/${encodeURIComponent(id)}`, payload);
}

// Numa transferência, a API remove também o lançamento da outra conta (excluirPar=true).
async function Transacao_Excluir(id) {
    return Delete(`Transacao/Excluir/${encodeURIComponent(id)}?excluirPar=true`);
}

// desfazerId: devolvido por Transacao_Excluir.
async function Transacao_DesfazerExclusao(desfazerId) {
    return Post(`Transacao/DesfazerExclusao/${encodeURIComponent(desfazerId)}`, {});
}

async function Transacao_Transferencia(transferenciaId) {
    return extrairDadosRetorno(await Get(`Transacao/Transferencia/${encodeURIComponent(transferenciaId)}`));
}

async function Transacao_AlterarTransferencia(transferenciaId, payload) {
    return Put(`Transacao/AlterarTransferencia/${encodeURIComponent(transferenciaId)}`, payload);
}

async function Transacao_Transferir(payload) {
    return Post('Transacao/Transferir', payload);
}
