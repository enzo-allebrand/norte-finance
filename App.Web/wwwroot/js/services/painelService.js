async function Painel_Obter(meses) {
    return extrairDadosRetorno(await Get('Painel/Obter' + montarQueryString({ meses })));
}

async function Painel_Estimativa(mes) {
    return extrairDadosRetorno(await Get('Painel/Estimativa' + montarQueryString({ mes })));
}
