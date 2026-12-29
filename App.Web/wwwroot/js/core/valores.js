// Campo de valor em reais com máscara de centavos: digitar 1250 mostra "12,50". Vale para <input type="text" data-moeda>;
// data-moeda="negativo" aceita saldo negativo ("-" no teclado ou o botão ±, porque o teclado numérico do celular não tem
// sinal). As páginas continuam usando .val(): ele devolve "12.50" (ou '') e aceita número.
const _valorTexto = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
const _formatoValor = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2 });
// 9.999.999.999,99, o limite da API.
const MAXIMO_DIGITOS_VALOR = 12;

function _textoDoValor(centavos, negativo) {
    return (negativo ? '-' : '') + _formatoValor.format(centavos / 100);
}

// Texto colado: "1.250,00", "1250.5", "R$ 1.250" ou "1250" são reais, não centavos. null = não é um valor.
function valorColado(texto) {
    const limpo = texto.replace(/[^\d.,-]/g, '');
    const decimal = /[.,](\d{1,2})$/.exec(limpo);
    const inteiro = (decimal ? limpo.slice(0, decimal.index) : limpo).replace(/\D/g, '');
    if (!inteiro && !decimal) {
        return null;
    }
    const valor = Number(`${inteiro || 0}.${decimal ? decimal[1] : 0}`);
    return limpo.startsWith('-') ? -valor : valor;
}

function ativarCampoValor(campo) {
    const aceitaNegativo = campo.dataset.moeda === 'negativo';

    if (aceitaNegativo && !$(campo).parent().is('.campo-valor')) {
        $(campo).wrap('<span class="campo-valor"></span>')
            .after('<button type="button" class="campo-data-botao" data-trocar-sinal aria-label="Trocar o sinal do valor" title="Trocar o sinal">±</button>');
    }

    Object.defineProperty(campo, 'value', {
        configurable: true,
        get() {
            const texto = _valorTexto.get.call(this);
            const digitos = texto.replace(/\D/g, '');
            return digitos ? ((texto.startsWith('-') ? -1 : 1) * Number(digitos) / 100).toFixed(2) : '';
        },
        set(valor) {
            const vazio = valor === '' || valor === null || valor === undefined || !Number.isFinite(Number(valor));
            _valorTexto.set.call(this, vazio ? '' : _textoDoValor(Math.round(Math.abs(Number(valor)) * 100), Number(valor) < 0));
        }
    });
}

$(document).on('input', 'input[data-moeda]', function (evento) {
    const texto = _valorTexto.get.call(this);
    const digitos = texto.replace(/\D/g, '').replace(/^0+/, '');
    // Um "-" em qualquer posição inverte; dois se anulam.
    const negativo = this.dataset.moeda === 'negativo' && (texto.match(/-/g) || []).length % 2 === 1;
    const apagando = /^delete/.test((evento.originalEvent && evento.originalEvent.inputType) || '');
    // Contado do fim: corrigir no meio do número não joga o cursor para o final.
    const depoisDoCursor = texto.length - this.selectionStart;

    // Apagou até sobrar só zeros: campo vazio de novo.
    const novo = !digitos && (apagando || !/\d/.test(texto))
        ? (negativo && !apagando ? '-' : '')
        : _textoDoValor(Number(digitos.slice(0, MAXIMO_DIGITOS_VALOR)), negativo);
    _valorTexto.set.call(this, novo);
    const posicao = Math.max(0, novo.length - depoisDoCursor);
    this.setSelectionRange(posicao, posicao);
});

$(document).on('paste', 'input[data-moeda]', function (evento) {
    evento.preventDefault();
    const valor = valorColado(evento.originalEvent.clipboardData.getData('text'));
    if (valor !== null && Math.abs(valor) < 10 ** (MAXIMO_DIGITOS_VALOR - 2)) {
        this.value = this.dataset.moeda === 'negativo' ? valor : Math.abs(valor);
        $(this).trigger('input');
    }
});

$(document).on('click', '[data-trocar-sinal]', function () {
    const campo = $(this).siblings('input[data-moeda]')[0];
    const valor = Number(campo.value);
    if (valor) {
        campo.value = -valor;
        $(campo).trigger('input');
    }
    campo.focus();
});

$(function () {
    $('input[data-moeda]').each(function () { ativarCampoValor(this); });
});
