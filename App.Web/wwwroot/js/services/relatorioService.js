// Mesmos filtros do Transacao_Listar + semTransferencias.
async function Relatorio_Extrato(filtro) {
    return extrairDadosRetorno(await Get('Relatorio/Extrato' + montarQueryString(filtro)));
}
