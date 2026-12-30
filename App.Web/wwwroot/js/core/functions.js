// Funções genéricas do front (carregado em todas as páginas, depois do requester.js). Antes de criar um
// helper numa página, procure aqui; função genérica nova vem para cá e na página fica só o que é da tela.
const CHAVE_TEMA = 'norte_theme';

// Mostra/oculta pelo atributo hidden (o site.css garante display: none). Vale também para <svg>, que não tem a
// propriedade "hidden" (por isso não usar .oculto(...) para esconder).
$.fn.oculto = function (oculto) {
    return this.each(function () {
        this.toggleAttribute('hidden', Boolean(oculto));
    });
};

/* ===== Texto e formatação ===== */

// Escapa & < > " ' (vale para conteúdo e atributo). Todo texto vindo da API passa por aqui antes de ir para o HTML.
function escaparHTML(valor) {
    if (valor === null || valor === undefined) {
        return '';
    }

    return String(valor)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

const _formatoMoeda = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });

function formatarMoeda(valor) {
    return _formatoMoeda.format(Number(valor || 0));
}

// Partes de "aaaa-mm-ddThh:mm[:ss]" sem converter fuso (a API grava o horário como o usuário digitou).
function _partesDataHora(iso) {
    const m = /^(\d{4})-(\d{2})-(\d{2})(?:T(\d{2}):(\d{2}))?/.exec(String(iso || ''));
    return m ? { ano: m[1], mes: m[2], dia: m[3], hora: m[4] || '00', minuto: m[5] || '00' } : null;
}

// "dd/mm/aaaa hh:mm"
function formatarDataHora(iso) {
    const p = _partesDataHora(iso);
    return p ? `${p.dia}/${p.mes}/${p.ano} ${p.hora}:${p.minuto}` : '';
}

// "aaaa-mm-dd" -> "dd/mm/aaaa"
function formatarData(isoData) {
    const p = _partesDataHora(isoData);
    return p ? `${p.dia}/${p.mes}/${p.ano}` : '';
}

// Date -> ISO no horário local (toISOString sozinho devolve em UTC).
function _isoLocal(data) {
    return new Date(data.getTime() - data.getTimezoneOffset() * 60000).toISOString();
}

// "aaaa-mm-ddThh:mm" com o horário atual (a hora não aparece na tela: só ordena os lançamentos do dia).
function agoraParaInput() {
    return _isoLocal(new Date()).slice(0, 16);
}

// Date (horário local) -> "aaaa-mm-dd"
function dataParaIso(data) {
    return _isoLocal(data).slice(0, 10);
}

function hojeIso() {
    return dataParaIso(new Date());
}

const NOMES_MESES = Object.freeze(['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho', 'Julho', 'Agosto', 'Setembro',
    'Outubro', 'Novembro', 'Dezembro']);
const NOMES_DIAS_SEMANA = Object.freeze(['Domingo', 'Segunda-feira', 'Terça-feira', 'Quarta-feira', 'Quinta-feira',
    'Sexta-feira', 'Sábado']);

// "2026-03" -> "mar/2026"
function formatarMesAno(aaaamm) {
    const [ano, mes] = aaaamm.split('-');
    return `${NOMES_MESES[Number(mes) - 1].slice(0, 3).toLowerCase()}/${ano}`;
}

// ("2026-12", 1) -> "2027-01"
function somarMeses(aaaamm, passo) {
    const [ano, mes] = aaaamm.split('-').map(Number);
    return new Date(Date.UTC(ano, mes - 1 + passo, 1)).toISOString().slice(0, 7);
}

// "2026-12" -> "Dezembro de 2026"
function formatarMesExtenso(aaaamm) {
    const [ano, mes] = aaaamm.split('-').map(Number);
    return `${NOMES_MESES[mes - 1]} de ${ano}`;
}

// "aaaa-mm-dd" -> 0 (domingo) a 6 (sábado)
function diaDaSemana(iso) {
    return new Date(iso + 'T00:00:00Z').getUTCDay();
}

// "aaaa-mm-dd" que existe no calendário e está na faixa aceita pela API (1900 a 2100).
function dataIsoValida(texto) {
    if (!/^\d{4}-\d{2}-\d{2}$/.test(texto || '')) {
        return false;
    }
    const data = new Date(texto + 'T00:00:00Z');
    return !Number.isNaN(data.getTime()) && data.toISOString().slice(0, 10) === texto
        && data.getUTCFullYear() >= 1900 && data.getUTCFullYear() <= 2100;
}

// Data ("aaaa-mm-dd") e hora ("hh:mm", só para manter a ordem do dia no extrato) -> API ("aaaa-mm-ddThh:mm:ss"); sem data = undefined (agora).
function dataHoraParaApi(data, hora) {
    return data ? `${data}T${hora || '00:00'}:00`.slice(0, 19) : undefined;
}

/* ===== Arquivos ===== */

function podeCompartilhar(arquivo) {
    return Boolean(navigator.canShare && navigator.canShare({ files: [arquivo] }));
}

async function compartilharArquivo(arquivo) {
    try {
        await navigator.share({ files: [arquivo] });
    } catch (erro) {
        // Fechou o painel sem escolher: não é erro.
        if (erro.name !== 'AbortError') {
            baixarArquivo(arquivo);
        }
    }
}

// No app da tela de início do iPhone o download não funciona: abre o painel do sistema, que tem "Salvar em Arquivos".
function salvarArquivo(arquivo) {
    return navigator.standalone && podeCompartilhar(arquivo) ? compartilharArquivo(arquivo) : baixarArquivo(arquivo);
}

function baixarArquivo(arquivo) {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(arquivo);
    link.download = arquivo.name;
    document.body.appendChild(link);
    link.click();
    link.remove();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
}

// 82.5 -> "82,5%"
function formatarPercentual(valor) {
    return `${Number(valor || 0).toLocaleString('pt-BR', { maximumFractionDigits: 1 })}%`;
}

function numeroOuNulo(valor) {
    if (valor === '' || valor === null || valor === undefined) {
        return null;
    }
    const numero = Number(valor);
    return Number.isFinite(numero) ? numero : null;
}

function iniciais(nome) {
    if (!nome) {
        return 'US';
    }
    const partes = nome.trim().split(/\s+/);
    if (partes.length === 1) {
        return partes[0].substring(0, 2).toUpperCase();
    }
    return (partes[0][0] + partes[partes.length - 1][0]).toUpperCase();
}

function primeiroNome(nome) {
    return nome ? nome.trim().split(/\s+/)[0] : '';
}

function obterParametroUrl(nome) {
    return new URLSearchParams(window.location.search).get(nome);
}

// Lê e tira da URL: um parâmetro que dispara uma ação não pode repetir ao atualizar a página.
function consumirParametroUrl(nome) {
    const url = new URL(window.location.href);
    const valor = url.searchParams.get(nome);
    if (valor !== null) {
        url.searchParams.delete(nome);
        window.history.replaceState(null, '', url.pathname + url.search);
    }
    return valor;
}

/* ===== Ícones (mesmos SVGs do app Angular) ===== */

const ICONES = Object.freeze({
    fechar: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" width="15" height="15" aria-hidden="true"><line x1="18" y1="6" x2="6" y2="18" /><line x1="6" y1="6" x2="18" y2="18" /></svg>',
    calendario: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" aria-hidden="true"><rect x="3" y="5" width="18" height="16" rx="2" /><line x1="3" y1="10" x2="21" y2="10" /><line x1="8" y1="3" x2="8" y2="7" /><line x1="16" y1="3" x2="16" y2="7" /></svg>',
    transferencia: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M17 3l4 4-4 4" /><path d="M3 7h18" /><path d="M7 21l-4-4 4-4" /><path d="M21 17H3" /></svg>',
    entrada: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.1"><line x1="7" y1="17" x2="17" y2="7" /><polyline points="7 7 17 7 17 17" /></svg>',
    saida: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.1"><line x1="7" y1="7" x2="17" y2="17" /><polyline points="17 7 17 17 7 17" /></svg>',
    editar: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><path d="M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7" /><path d="M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z" /></svg>',
    repetir: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="9" y="9" width="12" height="12" rx="2" /><path d="M5 15H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1h10a1 1 0 0 1 1 1v1" /></svg>',
    excluir: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><polyline points="3 6 5 6 21 6" /><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6" /><path d="M10 11v6M14 11v6" /><path d="M9 6V4a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2" /></svg>',
    conta: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="2" y="5" width="20" height="14" rx="2.5" /><line x1="2" y1="10" x2="22" y2="10" /></svg>',
    categoria: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><path d="M20.59 13.41l-7.17 7.17a2 2 0 0 1-2.83 0L2 12V2h10l8.59 8.59a2 2 0 0 1 0 2.82z" /><circle cx="7" cy="7" r="1" fill="currentColor" stroke="none" /></svg>',
    cofrinho: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round"><path d="M19 11a7 6 0 0 0-7-6c-1 0-2 .2-3 .6L6 4v3.400A6 6 0 0 0 4.300 10H2.500v4.500h2.200A7 7 0 0 0 7 16.800V20h3v-2h4v2h3v-3.200a6 6 0 0 0 2-5.800z" /><line x1="11" y1="8.500" x2="14.500" y2="8.500" /><circle cx="8" cy="11" r="0.600" /></svg>',
    cartao: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9"><rect x="2" y="5" width="20" height="14" rx="2.5" /><line x1="2" y1="10" x2="22" y2="10" /><line x1="6" y1="15" x2="11" y2="15" /></svg>',
    seta: '<svg class="account-tile-chevron" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><polyline points="9 18 15 12 9 6" /></svg>'
});

// Ícone circular do lançamento: transferência, entrada ou saída.
function htmlIconeTransacao(t) {
    if (t.transferenciaId) {
        return `<span class="feed-icon feed-icon-transfer" aria-hidden="true">${ICONES.transferencia}</span>`;
    }
    return t.tipo === 'R'
        ? `<span class="feed-icon feed-icon-income" aria-hidden="true">${ICONES.entrada}</span>`
        : `<span class="feed-icon feed-icon-expense" aria-hidden="true">${ICONES.saida}</span>`;
}

// Linha das listas (.feed-row). titulo, meta e valor são escapados aqui; icone, etiquetas e acoes são HTML pronto.
function htmlLinhaFeed({ icone, titulo, href, etiquetas = '', meta, valor, classeValor = '', acoes = '', classe = '' }) {
    const htmlTitulo = href
        ? `<a href="${escaparHTML(href)}" class="feed-title">${escaparHTML(titulo)}</a>`
        : `<span class="feed-title">${escaparHTML(titulo)}</span>`;

    return `
        <div class="feed-row ${classe}">
            <div class="feed-left">
                ${icone}
                <div class="feed-body">
                    <div class="feed-title-line">${htmlTitulo}${etiquetas}</div>
                    <span class="feed-meta">${escaparHTML(meta)}</span>
                </div>
            </div>
            <div class="feed-right">
                ${valor === undefined ? '' : `<span class="feed-amount num ${classeValor}">${escaparHTML(valor)}</span>`}
                ${acoes ? `<div class="row-actions">${acoes}</div>` : ''}
            </div>
        </div>`;
}

// Situação da conta a pagar pendente (retorno da API: diasParaVencer).
function htmlEtiquetaVencimento(c) {
    if (c.diasParaVencer < 0) {
        return '<span class="badge badge-expense">Vencida</span>';
    }
    return c.diasParaVencer <= 1 ? `<span class="badge badge-alerta">${c.diasParaVencer === 0 ? 'Vence hoje' : 'Vence amanhã'}</span>` : '';
}

// Barra de um limite: azul até 80%, amarela perto do fim e vermelha acima dele.
function htmlBarraLimite(o) {
    const classe = o.percentual > 100 ? 'estourado' : o.percentual >= 80 ? 'alerta' : 'normal';
    return `<div class="categoria-barra-trilho" role="progressbar" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${Math.min(100, Math.round(o.percentual))}" aria-label="${escaparHTML(o.categoriaDescricao)}">
            <div class="categoria-barra-preenchida ${classe}" style="width: ${Math.min(100, o.percentual)}%"></div>
        </div>`;
}

// Botões [data-editar] e [data-excluir] de listas e cartões. nome: "conta", "lançamento"...
function htmlBotaoEditar(id, nome) {
    return `<button type="button" class="row-icon-btn" data-editar="${id}" title="Editar ${nome}" aria-label="Editar ${nome}">${ICONES.editar}</button>`;
}

function htmlBotaoExcluir(id, nome) {
    return `<button type="button" class="row-icon-btn row-icon-btn-danger" data-excluir="${id}" title="Excluir ${nome}" aria-label="Excluir ${nome}">${ICONES.excluir}</button>`;
}

function classeDoTipo(tipo) {
    return tipo === 'R' ? 'positive' : 'negative';
}

// "+ R$ 10,00" (receita) ou "- R$ 10,00" (despesa)
function valorComSinal(tipo, valor) {
    return `${tipo === 'R' ? '+' : '-'} ${formatarMoeda(valor)}`;
}

/* ===== Armazenamento do navegador ===== */

// Pode estar bloqueado (aba anônima, política do navegador): nunca lança erro. Ler bloqueado = null.
function lerArmazenado(chave, armazenamento = 'localStorage') {
    try {
        return window[armazenamento].getItem(chave);
    } catch (e) {
        return null;
    }
}

// valor null apaga a chave.
function gravarArmazenado(chave, valor, armazenamento = 'localStorage') {
    try {
        if (valor === null) {
            window[armazenamento].removeItem(chave);
        } else {
            window[armazenamento].setItem(chave, valor);
        }
    } catch (e) { /* bloqueado: vale só para esta página */ }
}

/* ===== Tema claro/escuro ===== */

function temaAtual() {
    return document.documentElement.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
}

function aplicarTema(tema) {
    const normalizado = tema === 'dark' ? 'dark' : 'light';
    document.documentElement.setAttribute('data-theme', normalizado);
    gravarArmazenado(CHAVE_TEMA, normalizado);
    atualizarBotoesTema();
}

function alternarTema() {
    aplicarTema(temaAtual() === 'dark' ? 'light' : 'dark');
}

function atualizarBotoesTema() {
    const escuro = temaAtual() === 'dark';
    $('[data-alternar-tema]').each(function () {
        $(this).attr('title', escuro ? 'Tema claro' : 'Tema escuro');
        $(this).attr('aria-label', escuro ? 'Ativar tema claro' : 'Ativar tema escuro');
        $(this).find('.icone-tema-escuro').oculto(escuro);
        $(this).find('.icone-tema-claro').oculto(!escuro);
    });
}

/* ===== Alertas na página (.alert do layout) ===== */

// tipo: "error" | "success" | "warning" | "info". acao (opcional): { texto, onClick } vira um link dentro do alerta.
function mostrarAlerta(seletor, tipo, mensagem, acao) {
    const $container = $(seletor);
    const role = tipo === 'error' ? 'alert' : 'status';
    const $alerta = $(`<div class="alert alert-${tipo}" role="${role}"></div>`);

    if (acao) {
        const $corpo = $('<div class="alert-body"></div>');
        $corpo.append($('<span></span>').text(mensagem));
        $corpo.append($('<button type="button" class="link-inline"></button>').text(acao.texto).on('click', acao.onClick));
        $alerta.append($corpo);
    } else {
        $alerta.append($('<span></span>').text(mensagem));
    }

    $alerta.append($(`<button type="button" class="alert-dismiss" aria-label="Fechar aviso">${ICONES.fechar}</button>`)
        .on('click', function () { $alerta.remove(); }));

    $container.empty().append($alerta);
}

function limparAlertas(seletor) {
    $(seletor).empty();
}

// Falha da API: regra de negócio/validação vira aviso amarelo; erro real vira vermelho (com o código, se houver).
function mostrarErroApi(seletor, erro, fallback) {
    const retorno = extrairRetornoErro(erro, fallback);
    mostrarAlerta(seletor, retorno.status === STATUS_RETORNO_API.AVISO ? 'warning' : 'error', retorno.mensagem);
}

/* ===== Aviso com "Desfazer" (rodapé, some sozinho) ===== */

const DURACAO_DESFAZER_MS = 10000;

// desfazer(): async, chamada no clique. Um aviso por vez: o novo substitui o anterior.
function mostrarDesfazer(mensagem, desfazer) {
    $('.aviso-desfazer').remove();
    const $aviso = $('<div class="aviso-desfazer" role="status"></div>').append($('<span></span>').text(mensagem));
    const $botao = $('<button type="button">Desfazer</button>');

    let espera;
    const contar = () => {
        clearTimeout(espera);
        espera = setTimeout(() => $aviso.remove(), DURACAO_DESFAZER_MS);
    };
    // Não some enquanto o usuário está em cima dele.
    $aviso.on('mouseenter focusin', () => clearTimeout(espera)).on('mouseleave focusout', contar);
    $botao.on('click', async () => {
        clearTimeout(espera);
        $aviso.remove();
        await desfazer();
    });

    $('body').append($aviso.append($botao));
    contar();
}

/* ===== Modal (formulário em "sheet" no celular) ===== */

let _focoAntesDoModal = null;

// Abre um .modal-backdrop da página (marcado com hidden) e foca o primeiro campo.
function abrirModal(seletor) {
    const $modal = $(seletor);
    _focoAntesDoModal = document.activeElement;
    $modal.oculto(false).removeAttr('data-ocupado');
    const primeiro = $modal.find('input:not([type=hidden]):visible, select:visible, button:visible').filter(':not(.row-icon-btn)').first();
    (primeiro.length ? primeiro : $modal.find('.modal-dialog')).trigger('focus');
}

function fecharModal(seletor) {
    const $modal = $(seletor);
    if ($modal.prop('hidden')) {
        return;
    }
    $modal.oculto(true);
    $modal.trigger('modal:fechado');
    if (_focoAntesDoModal && typeof _focoAntesDoModal.focus === 'function') {
        _focoAntesDoModal.focus();
    }
    _focoAntesDoModal = null;
}

// Modal ocupado (salvando): não fecha por Esc, clique fora nem pelos botões de fechar.
function definirModalOcupado(seletor, ocupado) {
    $(seletor).attr('data-ocupado', ocupado ? '1' : null).find('[data-fechar-modal]').prop('disabled', ocupado);
}

$(document).on('click', '.modal-backdrop', function (evento) {
    if (evento.target === evento.currentTarget && !$(this).attr('data-ocupado') && !$(this).is('[data-confirmacao]')) {
        fecharModal(this);
    }
});

$(document).on('keydown', function (evento) {
    if (evento.key !== 'Escape') {
        return;
    }
    const $aberto = $('.modal-backdrop:not([hidden])').last();
    if ($aberto.length && !$aberto.attr('data-ocupado')) {
        if ($aberto.is('[data-confirmacao]')) {
            $aberto.find('[data-cancelar]').trigger('click');
        } else {
            fecharModal($aberto);
        }
    }
});

/* ===== Confirmação (mesmo visual do confirm-dialog do Angular) ===== */

// aoConfirmar: função async executada com o botão em "Processando..."; o diálogo fecha ao terminar
// (com sucesso ou erro: a tela mostra o resultado). Devolve true se confirmou.
function confirmarAcao({ titulo = 'Confirmar ação', mensagem = '', textoConfirmar = 'Confirmar', textoCancelar = 'Cancelar', perigoso = true, aoConfirmar }) {
    return new Promise(resolve => {
        const foco = document.activeElement;
        const $dialogo = $(`
            <div class="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="confirm-dialog-title" data-confirmacao>
                <div class="modal-dialog">
                    <h3 id="confirm-dialog-title"></h3>
                    <p></p>
                    <div class="modal-actions">
                        <button type="button" class="btn btn-secondary" data-cancelar></button>
                        <button type="button" class="${perigoso ? 'btn btn-danger-solid' : 'btn btn-primary'}" data-confirmar></button>
                    </div>
                </div>
            </div>`);

        $dialogo.find('h3').text(titulo);
        $dialogo.find('p').text(mensagem);
        $dialogo.find('[data-cancelar]').text(textoCancelar);
        $dialogo.find('[data-confirmar]').text(textoConfirmar);

        const fechar = confirmado => {
            $dialogo.remove();
            if (foco && typeof foco.focus === 'function') {
                foco.focus();
            }
            resolve(confirmado);
        };

        $dialogo.on('click', function (evento) {
            if (evento.target === evento.currentTarget && !$dialogo.attr('data-ocupado')) {
                fechar(false);
            }
        });
        $dialogo.find('[data-cancelar]').on('click', () => {
            if (!$dialogo.attr('data-ocupado')) {
                fechar(false);
            }
        });
        $dialogo.find('[data-confirmar]').on('click', async function () {
            if (!aoConfirmar) {
                fechar(true);
                return;
            }
            $dialogo.attr('data-ocupado', '1');
            $dialogo.find('button').prop('disabled', true);
            $(this).text('Processando...');
            try {
                await aoConfirmar();
            } finally {
                fechar(true);
            }
        });

        ($('#dialogos').length ? $('#dialogos') : $('body')).append($dialogo);
        $dialogo.find('[data-cancelar]').trigger('focus');
    });
}

/* ===== Buscas seguidas ===== */

// Filtro trocado antes da busca anterior voltar: as respostas podem chegar fora de ordem e a mais antiga
// sobrescreveria a tela. Uso: const busca = sequencia.proxima(); ...await...; if (!sequencia.ehUltima(busca)) return;
function criarSequenciaBuscas() {
    let ultima = 0;
    return {
        proxima: () => ++ultima,
        ehUltima: numero => numero === ultima
    };
}

/* ===== Botão com carregamento ===== */

function definirBotaoCarregando($botao, carregando, textoCarregando) {
    if (carregando) {
        $botao.data('texto-original', $botao.html());
        $botao.prop('disabled', true).html(`<span class="spinner"></span><span>${escaparHTML(textoCarregando)}</span>`);
    } else {
        $botao.prop('disabled', false);
        if ($botao.data('texto-original') !== undefined) {
            $botao.html($botao.data('texto-original'));
        }
    }
}

$(function () {
    atualizarBotoesTema();
    $(document).on('click', '[data-alternar-tema]', alternarTema);
});
