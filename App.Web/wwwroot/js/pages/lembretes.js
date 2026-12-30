// Lembrete diário: notificações deste aparelho (js/core/notificacoes.js), horário e instalação do app.
let lembrete = null;
let conviteInstalacao = null;

// Chrome, Edge e Samsung Internet oferecem a instalação pelo próprio site; os outros, só pelo menu do navegador.
window.addEventListener('beforeinstallprompt', evento => {
    evento.preventDefault();
    conviteInstalacao = evento;
    $('#btnInstalar').oculto(false);
});

$(function () {
    $('#btnAtivar').on('click', ativar);
    $('#btnDesativar').on('click', desativar);
    $('#btnTeste').on('click', enviarTeste);
    $('#btnInstalar').on('click', instalar);
    $('#ativo').on('change', atualizarOpcoes);
    $('#formLembrete').on('submit', function (evento) {
        evento.preventDefault();
        salvar();
    });

    $('#secaoInstalar').oculto(appInstalado());
    carregar();
});

async function carregar() {
    try {
        lembrete = await Lembrete_Obter();
        preencherFormulario();
        await atualizarAparelho();
        $('#painelLembretes').oculto(false);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Erro ao carregar os lembretes.');
    } finally {
        $('#carregando').oculto(true);
    }
}

function preencherFormulario() {
    $('#ativo').prop('checked', lembrete.ativo);
    $('#horario').val(lembrete.horario);
    $('#lembrarSempre').prop('checked', lembrete.lembrarSempre);
    atualizarOpcoes();
}

function atualizarOpcoes() {
    $('#lembrarSempre').prop('disabled', !$('#ativo').is(':checked'));
}

async function atualizarAparelho() {
    const inscricao = await inscricaoAtual();
    const ativo = Boolean(inscricao) && Notification.permission === 'granted' && lembrete.endpoints.includes(inscricao.endpoint);
    let texto = 'As notificações estão desativadas neste aparelho.';
    let podeAtivar = true;

    if (ativo) {
        texto = 'As notificações estão ativas neste aparelho.';
    } else if (!lembrete.disponivel) {
        texto = 'As notificações ainda não estão disponíveis no servidor.';
        podeAtivar = false;
    } else if (!pushSuportado()) {
        texto = ehIos() && !appInstalado()
            ? 'No iPhone, instale o Norte na Tela de Início para receber notificações. Veja como abaixo.'
            : 'Este navegador não oferece notificações. Atualize o navegador ou use outro.';
        podeAtivar = false;
    } else if (Notification.permission === 'denied') {
        texto = 'As notificações estão bloqueadas. Libere o Norte nas configurações de notificação do navegador ou do celular e recarregue esta página.';
        podeAtivar = false;
    }

    $('#textoAparelho').text(texto);
    $('#btnAtivar').oculto(ativo || !podeAtivar);
    $('#btnTeste, #btnDesativar').oculto(!ativo);
}

async function ativar() {
    const $botao = $('#btnAtivar');
    limparAlertas('#alertas');

    // Antes de qualquer outra espera: o Safari só mostra o pedido como resposta direta ao toque.
    const permissao = await Notification.requestPermission();
    if (permissao !== 'granted') {
        await atualizarAparelho();
        return;
    }

    definirBotaoCarregando($botao, true, 'Ativando...');
    try {
        const retorno = await inscreverAparelho(lembrete.chavePublica);
        lembrete = retorno.data;
        preencherFormulario();
        mostrarAlerta('#alertas', 'success', retorno.message);
    } catch (erro) {
        // DOMException (o serviço de push do navegador recusou) não tem resposta HTTP.
        if (erro instanceof DOMException) {
            mostrarAlerta('#alertas', 'error', 'O navegador não conseguiu ativar as notificações. Verifique a conexão e tente de novo.');
        } else {
            mostrarErroApi('#alertas', erro, 'Não foi possível ativar as notificações.');
        }
    } finally {
        definirBotaoCarregando($botao, false);
        await atualizarAparelho();
    }
}

async function desativar() {
    const $botao = $('#btnDesativar');
    limparAlertas('#alertas');
    definirBotaoCarregando($botao, true, 'Desativando...');
    try {
        await desinscreverAparelho();
        mostrarAlerta('#alertas', 'success', 'Notificações desativadas neste aparelho.');
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível desativar as notificações.');
    } finally {
        definirBotaoCarregando($botao, false);
        await atualizarAparelho();
    }
}

async function enviarTeste() {
    const $botao = $('#btnTeste');
    limparAlertas('#alertas');
    definirBotaoCarregando($botao, true, 'Enviando...');
    try {
        const retorno = await Lembrete_EnviarTeste();
        mostrarAlerta('#alertas', 'success', retorno.message);
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível enviar o teste.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}

async function salvar() {
    const horario = $('#horario').val();
    if (!horario) {
        mostrarAlerta('#alertas', 'error', 'Informe o horário do lembrete.');
        return;
    }

    const $botao = $('#btnSalvar');
    limparAlertas('#alertas');
    definirBotaoCarregando($botao, true, 'Salvando...');
    try {
        const retorno = await Lembrete_Salvar({
            ativo: $('#ativo').is(':checked'),
            horario: horario.slice(0, 5),
            lembrarSempre: $('#lembrarSempre').is(':checked')
        });
        lembrete = retorno.data;
        preencherFormulario();
        if (lembrete.ativo && lembrete.endpoints.length === 0) {
            mostrarAlerta('#alertas', 'warning', 'Lembrete salvo, mas nenhum aparelho está com as notificações ativas.');
        } else {
            mostrarAlerta('#alertas', 'success', retorno.message);
        }
    } catch (erro) {
        mostrarErroApi('#alertas', erro, 'Não foi possível salvar o lembrete.');
    } finally {
        definirBotaoCarregando($botao, false);
    }
}

async function instalar() {
    if (!conviteInstalacao) {
        return;
    }
    const convite = conviteInstalacao;
    conviteInstalacao = null;
    $('#btnInstalar').oculto(true);
    convite.prompt();
    const escolha = await convite.userChoice;
    if (escolha.outcome === 'accepted') {
        $('#secaoInstalar').oculto(true);
    }
}
