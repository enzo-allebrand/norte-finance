async function Agenda_Mes(ano, mes) {
    return extrairDadosRetorno(await Get('Agenda/Mes' + montarQueryString({ ano, mes })));
}

// data: "aaaa-mm-dd"
async function Agenda_MarcarSemGastos(data) {
    return Post('Agenda/MarcarSemGastos', { data });
}

async function Agenda_DesmarcarSemGastos(data) {
    return Delete(`Agenda/DesmarcarSemGastos/${encodeURIComponent(data)}`);
}
