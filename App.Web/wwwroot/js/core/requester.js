// Chamadas à API. Toda resposta é o RetornoApi { status, data, message, token, codigoErro }.
//  - Header Authorization com o token do cookie NF-Token.
//  - Resposta com "token" (login, cadastro e toda resposta autenticada: sessão deslizante) -> grava o cookie.
//  - 401 fora do login: sessão expirada/inválida -> limpa o cookie e volta para o login.
//  - 403 "acesso_negado": avisa e volta para o início.
//  - Demais falhas (400 aviso, 409, 429, 500 com código) seguem para a tela (reject).
const API_FALLBACK_DEV = 'https://localhost:7290/';

const STATUS_RETORNO_API = Object.freeze({
    SUCESSO: 'success',
    AVISO: 'aviso',
    ERRO: 'error',
    ACESSO_NEGADO: 'acesso_negado'
});

async function Get(url) {
    return _Requisicao({ type: 'GET' }, url);
}

async function Post(url, data) {
    return _Requisicao(_CorpoJson('POST', data), url);
}

async function Put(url, data) {
    return _Requisicao(_CorpoJson('PUT', data), url);
}

async function Delete(url) {
    return _Requisicao({ type: 'DELETE' }, url);
}

function _CorpoJson(metodo, data) {
    return {
        type: metodo,
        data: JSON.stringify(data || {}),
        contentType: 'application/json; charset=utf-8',
        processData: false
    };
}

function _Requisicao(configuracao, url) {
    return new Promise((resolve, reject) => {
        const token = ObterToken();

        $.ajax({
            ...configuracao,
            url: ResolveUrl(url),
            dataType: 'json',
            headers: token ? { 'Authorization': 'Bearer ' + token } : {},
            success: function (response) {
                // Resposta atrasada não renova uma sessão que já mudou (saída, outro login ou troca de senha).
                if (response && response.token && (ObterToken() === token || _TrocaSessao(url))) {
                    SalvarToken(response.token);
                }
                resolve(response);
            },
            error: function (response) {
                _OnError(response, reject, url, token);
            }
        });
    });
}

function GetApiAddress() {
    const base = window.APP_CONFIG && window.APP_CONFIG.apiBase;
    if (base) {
        return base.endsWith('/') ? base : base + '/';
    }

    if (window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1') {
        return API_FALLBACK_DEV;
    }

    return '/api/';
}

function ResolveUrl(url) {
    return /^https?:\/\//.test(url) ? url : GetApiAddress() + url;
}

// Objeto de filtros -> "?a=1&b=2" (ou ""). Vazio, null e false são omitidos.
function montarQueryString(filtro) {
    const params = new URLSearchParams();
    Object.entries(filtro || {}).forEach(([chave, valor]) => {
        if (valor !== null && valor !== undefined && valor !== false && String(valor).trim() !== '') {
            params.append(chave, String(valor).trim());
        }
    });
    const query = params.toString();
    return query ? '?' + query : '';
}

// Dados do RetornoApi (ou a própria resposta, se não vier no envelope).
function extrairDadosRetorno(response) {
    if (response && typeof response === 'object' && 'status' in response) {
        return response.data;
    }
    return response;
}

function _LerPayloadErro(erro) {
    if (erro && erro.responseJSON) {
        return erro.responseJSON;
    }

    if (erro && erro.responseText) {
        try {
            return JSON.parse(erro.responseText);
        } catch (e) {
            return null;
        }
    }

    return null;
}

// Converte a falha de uma requisição em { status, mensagem } para os alertas da tela.
// Erro real registrado no LogErro vem com o código que o usuário informa ao suporte.
function extrairRetornoErro(erro, fallback) {
    fallback = fallback || 'Ocorreu um erro. Tente novamente.';

    if (!erro) {
        return { status: STATUS_RETORNO_API.ERRO, mensagem: fallback };
    }

    if (typeof erro === 'string') {
        return { status: STATUS_RETORNO_API.ERRO, mensagem: erro };
    }

    if (erro.status === 0) {
        return {
            status: STATUS_RETORNO_API.ERRO,
            mensagem: 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.'
        };
    }

    const payload = _LerPayloadErro(erro);
    const statusPorHttp = [400, 409, 429].indexOf(erro.status) > -1 ? STATUS_RETORNO_API.AVISO : STATUS_RETORNO_API.ERRO;

    if (payload && typeof payload === 'object' && payload.message) {
        const mensagem = payload.codigoErro ? `${payload.message} (Código: ${payload.codigoErro})` : payload.message;
        return { status: payload.status || statusPorHttp, mensagem: mensagem };
    }

    if (erro.status >= 500) {
        return { status: STATUS_RETORNO_API.ERRO, mensagem: 'Erro interno no servidor. Tente novamente em instantes.' };
    }

    return { status: statusPorHttp, mensagem: fallback };
}

function extrairMensagemErro(erro, fallback) {
    return extrairRetornoErro(erro, fallback).mensagem;
}

function _EhRotaDeAcesso(url) {
    return /^(Login\/|Usuario\/(Cadastrar|ConfirmarEmail|SolicitarRecuperacao|RedefinirSenha))/.test(url || '');
}

// O token destas respostas é de uma sessão nova: vale sempre.
function _TrocaSessao(url) {
    return _EhRotaDeAcesso(url) || url === 'Usuario/AlterarSenha';
}

// Evita empilhar vários redirecionamentos quando várias requisições falham juntas.
let _saindoDaSessao = false;

function _OnError(response, reject, url, tokenEnviado) {
    const payload = _LerPayloadErro(response);

    // Sessão expirada/inválida: a promise fica pendente (a tela não mostra erro por cima do redirecionamento).
    // Se o token já foi trocado enquanto o pedido estava a caminho, a sessão atual continua valendo.
    const tokenAtual = ObterToken();
    if (response.status === 401 && !_EhRotaDeAcesso(url) && (!tokenAtual || tokenAtual === tokenEnviado)) {
        if (!_saindoDaSessao) {
            _saindoDaSessao = true;
            LimparSessao();
            window.location.replace('/login?sessao=expirada');
        }
        return;
    }

    if (response.status === 403 && payload && payload.status === STATUS_RETORNO_API.ACESSO_NEGADO) {
        if (!_saindoDaSessao) {
            _saindoDaSessao = true;
            window.alert(payload.message || 'Você não tem permissão para acessar esta funcionalidade.');
            window.location.replace('/');
        }
        return;
    }

    reject(response);
}
