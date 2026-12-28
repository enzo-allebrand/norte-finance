// Web Push neste aparelho: inscrição no navegador + registro na API. Usado pela tela de lembretes e pelo
// layout (sair da conta e renovar a inscrição).
// CHAVE_PUSH guarda o endpoint ativado aqui: é como o app sabe que deve recriar a inscrição se o navegador a perder.
const CHAVE_PUSH = 'norte_push_endpoint';
const CHAVE_PUSH_CONFERIDO = 'norte_push_conferido';

function pushSuportado() {
    return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
}

// iPadOS se apresenta como Mac; a tela de toque denuncia.
function ehIos() {
    return /iPhone|iPad|iPod/.test(navigator.userAgent)
        || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);
}

function appInstalado() {
    return window.matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;
}

async function inscricaoAtual() {
    if (!pushSuportado()) {
        return null;
    }
    const registro = await navigator.serviceWorker.getRegistration('/');
    return registro ? registro.pushManager.getSubscription() : null;
}

function _chaveParaBytes(base64url) {
    const base64 = base64url.replace(/-/g, '+').replace(/_/g, '/');
    return Uint8Array.from(atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '=')), c => c.charCodeAt(0));
}

// Inscreve o navegador (a permissão já deve ter sido concedida) e registra na API. Devolve o RetornoApi.
async function inscreverAparelho(chavePublica) {
    await navigator.serviceWorker.register('/sw.js');
    const registro = await navigator.serviceWorker.ready;

    // Sempre nova: uma inscrição antiga pode ser de outra chave do servidor e o navegador recusaria a troca.
    const anterior = await registro.pushManager.getSubscription();
    if (anterior) {
        await anterior.unsubscribe();
    }

    const inscricao = await registro.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: _chaveParaBytes(chavePublica)
    });
    const dados = inscricao.toJSON();

    try {
        const retorno = await Lembrete_InscreverAparelho({ endpoint: dados.endpoint, p256dh: dados.keys.p256dh, auth: dados.keys.auth });
        gravarArmazenado(CHAVE_PUSH, dados.endpoint);
        return retorno;
    } catch (erro) {
        await inscricao.unsubscribe();
        throw erro;
    }
}

async function desinscreverAparelho() {
    const inscricao = await inscricaoAtual();
    gravarArmazenado(CHAVE_PUSH, null);
    if (!inscricao) {
        return;
    }
    // Primeiro no navegador: mesmo que a API falhe, este aparelho para de receber (e ela apaga a inscrição no próximo envio).
    await inscricao.unsubscribe();
    await Lembrete_RemoverAparelho(inscricao.endpoint);
}

// Ao sair: quem usar o aparelho depois não recebe os lembretes desta conta. Nunca impede a saída.
async function desinscreverAoSair() {
    const limite = new Promise(resolve => setTimeout(resolve, 2500));
    try {
        await Promise.race([desinscreverAparelho(), limite]);
    } catch (e) { /* sem conexão: a inscrição já foi cancelada no navegador */ }
}

// O navegador pode trocar ou perder a inscrição (comum no iPhone), e a API a apaga na troca de senha. Uma vez por sessão, refaz sem perguntar nada.
async function renovarInscricaoSePerdida() {
    const endpoint = lerArmazenado(CHAVE_PUSH);
    if (!endpoint || lerArmazenado(CHAVE_PUSH_CONFERIDO, 'sessionStorage') || !pushSuportado() || Notification.permission !== 'granted') {
        return;
    }
    gravarArmazenado(CHAVE_PUSH_CONFERIDO, '1', 'sessionStorage');

    try {
        const inscricao = await inscricaoAtual();
        const lembrete = await Lembrete_Obter();
        const perdidaNoNavegador = !inscricao || inscricao.endpoint !== endpoint;
        // A troca de senha apaga as inscrições na API. Só com o lembrete ligado: outra conta neste navegador não é inscrita sozinha.
        const perdidaNaApi = lembrete.ativo && !lembrete.endpoints.includes(endpoint);
        if (lembrete.disponivel && (perdidaNoNavegador || perdidaNaApi)) {
            await inscreverAparelho(lembrete.chavePublica);
        }
    } catch (e) {
        // Fica para a próxima sessão; a tela de lembretes mostra o estado real.
    }
}
