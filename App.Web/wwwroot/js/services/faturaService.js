// mes "aaaa-mm"; vazio = a mais antiga por pagar ou, sem nenhuma, a aberta.
async function Fatura_Obter(contaId, mes) {
    return extrairDadosRetorno(await Get(`Fatura/Obter/${encodeURIComponent(contaId)}` + montarQueryString({ mes })));
}

async function Fatura_Pagar(payload) {
    return Post('Fatura/Pagar', payload);
}
