// filtro: { contaId, categoriaId, tipo ("R"/"D"), dataInicio, dataFim ("aaaa-mm-dd"), busca }. Vazios são omitidos.
async function Transacao_Listar(filtro) {
    const params = new URLSearchParams();
    Object.entries(filtro || {}).forEach(([chave, valor]) => {
        if (valor !== null && valor !== undefined && String(valor).trim() !== '') {
            params.append(chave, String(valor).trim());
        }
    });
    const query = params.toString();
    return extrairDadosRetorno(await Get('Transacao/Listar' + (query ? '?' + query : '')));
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

async function Transacao_Transferir(payload) {
    return Post('Transacao/Transferir', payload);
}
