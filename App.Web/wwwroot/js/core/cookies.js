// Cookies do front. O token de sessão fica no cookie "NF-Token" (lido pelo JS e enviado no header
// Authorization; a API não lê cookies), como o "CP-Token" do Portal do Servidor.
//  - Sessão comum: cookie de sessão (some ao fechar o navegador); o token é renovado a cada resposta.
//  - "Mantenha-me conectado": o token traz "sessao_expira" e o cookie fica persistente até esse teto.
const COOKIE_TOKEN = 'NF-Token';

// Payload do JWT, sem validar assinatura: o front só lê prazos; quem valida é a API.
function LerPayloadToken(token) {
    try {
        const parte = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
        return JSON.parse(atob(parte));
    } catch (e) {
        return null;
    }
}

// Teto da sessão "Mantenha-me conectado" (Date), ou null em sessão comum.
function TetoSessaoDoToken(token) {
    const payload = LerPayloadToken(token || '');
    if (!payload || !payload.sessao_expira) {
        return null;
    }

    return new Date(Number(payload.sessao_expira) * 1000);
}

// Com "expira" (Date) o cookie é persistente; sem ele, dura a sessão do navegador.
function SetCookie(nome, valor, expira) {
    let cookie = `${encodeURIComponent(nome)}=${encodeURIComponent(valor || '')}; path=/; SameSite=Lax`;
    if (expira instanceof Date && !Number.isNaN(expira.getTime())) {
        cookie += `; expires=${expira.toUTCString()}`;
    }
    if (window.location.protocol === 'https:') {
        cookie += '; Secure';
    }
    document.cookie = cookie;
}

function GetCookie(nome) {
    const prefixo = `${encodeURIComponent(nome)}=`;
    const partes = document.cookie ? document.cookie.split(';') : [];
    for (const parte of partes) {
        const item = parte.trim();
        if (item.startsWith(prefixo)) {
            try {
                return decodeURIComponent(item.substring(prefixo.length));
            } catch (e) {
                return null;
            }
        }
    }
    return null;
}

function DeleteCookie(nome) {
    let cookie = `${encodeURIComponent(nome)}=; path=/; SameSite=Lax; expires=Thu, 01 Jan 1970 00:00:00 GMT`;
    if (window.location.protocol === 'https:') {
        cookie += '; Secure';
    }
    document.cookie = cookie;
}

function SalvarToken(token) {
    if (token) {
        SetCookie(COOKIE_TOKEN, token, TetoSessaoDoToken(token));
    }
}

function ObterToken() {
    return GetCookie(COOKIE_TOKEN);
}

function LimparSessao() {
    DeleteCookie(COOKIE_TOKEN);
}
