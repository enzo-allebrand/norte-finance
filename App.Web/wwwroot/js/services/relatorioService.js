// Mesmos filtros do Transacao_Listar + semTransferencias.
async function Relatorio_Extrato(filtro) {
    const params = new URLSearchParams();
    Object.entries(filtro || {}).forEach(([chave, valor]) => {
        if (valor !== null && valor !== undefined && valor !== false && String(valor).trim() !== '') {
            params.append(chave, String(valor).trim());
        }
    });
    const query = params.toString();
    return extrairDadosRetorno(await Get('Relatorio/Extrato' + (query ? '?' + query : '')));
}
