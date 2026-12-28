// Tela de acesso: entrar, criar conta (com código por e-mail) e recuperar a senha. Um formulário só; cada modo mostra
// os campos que usa. E-mail e senha continuam preenchidos ao passar para o modo do código.
const SEGUNDOS_REENVIO = 60;

const MODOS = {
    login: { campos: ['campoEmail', 'campoSenha', 'campoManterConectado', 'linkRecuperar'], abas: true, botao: 'Entrar', aguarde: 'Entrando...', enviar: entrar },
    cadastro: { campos: ['campoNome', 'campoEmail', 'campoSenha'], abas: true, botao: 'Criar conta', aguarde: 'Criando conta...', enviar: cadastrar },
    confirmar: { titulo: 'Confirme seu e-mail', campos: ['campoCodigo', 'acoesCodigo'], botao: 'Confirmar', aguarde: 'Confirmando...', enviar: confirmarEmail },
    recuperar: { titulo: 'Recuperar senha', campos: ['campoEmail', 'acoesVoltar'], botao: 'Enviar código', aguarde: 'Enviando...', enviar: pedirRecuperacao },
    redefinir: { titulo: 'Criar nova senha', campos: ['campoCodigo', 'campoSenha', 'acoesCodigo'], botao: 'Salvar nova senha', aguarde: 'Salvando...', enviar: redefinirSenha }
};

let modoAcesso = 'login';
// O que pede outro código no modo atual (login, cadastro ou recuperação).
let reenviarCodigo = null;
let _contagemReenvio = null;

$(function () {
    // Já tem sessão: vai direto para o início (a API confirma o token na primeira chamada).
    if (ObterToken()) {
        window.location.replace('/');
        return;
    }

    if (obterParametroUrl('sessao') === 'expirada') {
        mostrarAlerta('#alertas', 'info', 'Sua sessão expirou. Entre novamente para continuar.');
    }

    $('[data-modo]').on('click', function () {
        definirModo($(this).data('modo'));
    });

    $('#btnMostrarSenha').on('click', function () {
        const mostrar = $('#senha').attr('type') === 'password';
        $('#senha').attr('type', mostrar ? 'text' : 'password');
        $(this).attr('aria-label', mostrar ? 'Ocultar senha' : 'Mostrar senha');
        $(this).find('.icone-olho').oculto(mostrar);
        $(this).find('.icone-olho-fechado').oculto(!mostrar);
    });

    $('#btnReenviar').on('click', () => executar($('#btnReenviar'), 'Enviando...', async () => {
        await reenviarCodigo();
        mostrarAlerta('#alertas', 'success', 'Enviamos um novo código. Use sempre o mais recente.');
        // Depois de o botão voltar ao normal.
        setTimeout(aguardarReenvio);
    }));

    $('#formAcesso').on('submit', function (evento) {
        evento.preventDefault();
        const modo = MODOS[modoAcesso];
        executar($('#btnEnviar'), modo.aguarde, modo.enviar);
    });

    $('#email').trigger('focus');
});

function definirModo(nome) {
    const modo = MODOS[nome];
    modoAcesso = nome;

    $('[data-campo]').each(function () {
        $(this).oculto(!modo.campos.includes(this.id));
    });
    $('#abas').oculto(!modo.abas);
    $('#tituloModo').oculto(Boolean(modo.abas)).text(modo.titulo || '');
    $('#abaEntrar').toggleClass('active', nome === 'login').attr('aria-selected', String(nome === 'login'));
    $('#abaCadastrar').toggleClass('active', nome === 'cadastro').attr('aria-selected', String(nome === 'cadastro'));
    $('#rotuloSenha').text(nome === 'redefinir' ? 'Nova senha' : 'Senha');
    $('#senha').attr('autocomplete', nome === 'login' ? 'current-password' : 'new-password');
    $('#btnEnviar').html(`<span>${modo.botao}</span>`);
    $('#codigo').val('');
    limparAlertas('#alertas');

    $('#formAcesso').find('input:visible').first().trigger('focus');
}

function abrirModoCodigo(modo, mensagem, reenviar) {
    reenviarCodigo = reenviar;
    definirModo(modo);
    mostrarAlerta('#alertas', 'info', mensagem);
    aguardarReenvio();
}

// A API não manda outro código em menos de 1 minuto.
function aguardarReenvio() {
    clearInterval(_contagemReenvio);
    let restante = SEGUNDOS_REENVIO;
    const mostrar = () => $('#btnReenviar').prop('disabled', restante > 0)
        .text(restante > 0 ? `Reenviar código (${restante}s)` : 'Reenviar código');
    mostrar();
    _contagemReenvio = setInterval(() => {
        restante--;
        mostrar();
        if (restante <= 0) {
            clearInterval(_contagemReenvio);
        }
    }, 1000);
}

// Roda a ação com o botão ocupado e mostra o erro (validação da tela ou da API) no alerta.
async function executar($botao, aguarde, acao) {
    limparAlertas('#alertas');
    definirBotaoCarregando($botao, true, aguarde);
    const modo = modoAcesso;
    try {
        await acao();
    } catch (erro) {
        mostrarAlerta('#alertas', 'error', erro instanceof Error ? erro.message : extrairMensagemErro(erro, 'Não foi possível concluir. Tente novamente.'));
    } finally {
        definirBotaoCarregando($botao, false);
        // Mudou de modo durante a ação: o botão voltou com o texto anterior.
        if (modo !== modoAcesso) {
            $('#btnEnviar').html(`<span>${MODOS[modoAcesso].botao}</span>`);
        }
    }
}

/* ===== Campos ===== */

function lerEmail() {
    const email = $('#email').val().trim();
    if (!email || email.indexOf('@') < 0) {
        throw new Error('Informe um endereço de e-mail válido.');
    }
    return email;
}

function lerSenha() {
    const senha = $('#senha').val();
    if (!senha || senha.length < 6) {
        throw new Error('A senha deve ter pelo menos 6 caracteres.');
    }
    return senha;
}

function lerCodigo() {
    const codigo = $('#codigo').val().replace(/\s/g, '');
    if (!/^\d{6}$/.test(codigo)) {
        throw new Error('Informe os 6 números do código.');
    }
    return codigo;
}

/* ===== Ações ===== */

// Só a agenda pede para voltar (guarda-sessao.js); qualquer outro valor vai para o início.
function irParaDestino() {
    const destino = lerArmazenado('norte_destino', 'sessionStorage');
    gravarArmazenado('norte_destino', null, 'sessionStorage');
    gravarArmazenado(CHAVE_PUSH_CONFERIDO, null, 'sessionStorage');
    window.location.replace(/^\/agenda(\?|$)/.test(destino || '') ? destino : '/');
}

function manterConectado() {
    return $('#manterConectado').is(':checked');
}

async function entrar() {
    const payload = { email: lerEmail(), senha: lerSenha(), manterConectado: manterConectado() };
    const usuario = await Login_Logar(payload);
    if (usuario && usuario.confirmacaoPendente) {
        abrirModoCodigo('confirmar', `Falta confirmar seu e-mail. Enviamos um código para ${payload.email}.`, () => Login_Logar(payload));
        return;
    }
    irParaDestino();
}

async function cadastrar() {
    const nome = $('#nome').val().trim();
    if (!nome) {
        throw new Error('Informe seu nome.');
    }
    const payload = { nome, email: lerEmail(), senha: lerSenha() };
    await Usuario_Cadastrar(payload);
    abrirModoCodigo('confirmar', `Enviamos um código para ${payload.email}. Se não chegar, olhe a caixa de spam.`, () => Usuario_Cadastrar(payload));
}

async function confirmarEmail() {
    await Usuario_ConfirmarEmail({ email: lerEmail(), senha: lerSenha(), codigo: lerCodigo(), manterConectado: manterConectado() });
    irParaDestino();
}

async function pedirRecuperacao() {
    const email = lerEmail();
    const retorno = await Usuario_SolicitarRecuperacao(email);
    $('#senha').val('');
    abrirModoCodigo('redefinir', retorno.message, () => Usuario_SolicitarRecuperacao(email));
}

async function redefinirSenha() {
    const retorno = await Usuario_RedefinirSenha({ email: lerEmail(), codigo: lerCodigo(), novaSenha: lerSenha() });
    $('#senha').val('');
    definirModo('login');
    mostrarAlerta('#alertas', 'success', retorno.message);
}
