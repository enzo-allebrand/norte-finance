async function LancamentoFixo_Listar() {
    return extrairDadosRetorno(await Get('LancamentoFixo/Listar'));
}

async function LancamentoFixo_Incluir(payload) {
    return Post('LancamentoFixo/Incluir', payload);
}

async function LancamentoFixo_Alterar(id, payload) {
    return Put(`LancamentoFixo/Alterar/${encodeURIComponent(id)}`, payload);
}

async function LancamentoFixo_AlterarStatus(id, ativo) {
    return Post(`LancamentoFixo/AlterarStatus/${encodeURIComponent(id)}?ativo=${ativo ? 'true' : 'false'}`);
}

async function LancamentoFixo_Excluir(id) {
    return Delete(`LancamentoFixo/Excluir/${encodeURIComponent(id)}`);
}

// Próximas 3 datas da regra (prévia no formulário; não grava nada).
async function LancamentoFixo_Simular(regra, dia, dataInicio) {
    const params = new URLSearchParams({ regra: String(regra), dia: String(dia) });
    if (dataInicio) {
        params.append('dataInicio', dataInicio);
    }
    return extrairDadosRetorno(await Get('LancamentoFixo/Simular?' + params.toString()));
}
