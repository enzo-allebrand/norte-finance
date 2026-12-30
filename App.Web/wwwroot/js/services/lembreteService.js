async function Lembrete_Obter() {
    return extrairDadosRetorno(await Get('Lembrete/Obter'));
}

// payload: { ativo, horario ("HH:mm"), lembrarSempre }
async function Lembrete_Salvar(payload) {
    return Put('Lembrete/Salvar', payload);
}

// payload: { endpoint, p256dh, auth }
async function Lembrete_InscreverAparelho(payload) {
    return Post('Lembrete/InscreverAparelho', payload);
}

async function Lembrete_RemoverAparelho(endpoint) {
    return Post('Lembrete/RemoverAparelho', { endpoint });
}

async function Lembrete_EnviarTeste() {
    return Post('Lembrete/EnviarTeste');
}
