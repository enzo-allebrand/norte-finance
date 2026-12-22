async function Dashboard_Resumo() {
    return extrairDadosRetorno(await Get('Dashboard/Resumo'));
}
