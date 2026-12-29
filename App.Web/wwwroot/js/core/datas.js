// Campo de data sempre em dd/mm/aaaa. O <input type="date"> do navegador segue o idioma dele (em inglês, mm/dd/aaaa) e
// não dá para mudar. Aqui o que aparece é um campo de texto; o original fica por baixo, com o valor em aaaa-mm-dd e o
// calendário. As páginas continuam usando $('#campo').val() e o evento change do original, sem saber da troca.
const _valorNativo = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');

// "1/2/26" -> "01/02/26"; "01022026" -> "01/02/2026"
function mascararData(texto) {
    const digitos = texto.split(/\D+/)
        .map((parte, i, partes) => (i < 2 && i < partes.length - 1 && parte.length === 1 ? `0${parte}` : parte))
        .join('').slice(0, 8);
    return [digitos.slice(0, 2), digitos.slice(2, 4), digitos.slice(4)].filter(Boolean).join('/');
}

// "dd/mm/aaaa" -> "aaaa-mm-dd"; '' se não for uma data.
function dataDigitadaParaIso(texto) {
    const m = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(texto);
    const iso = m ? `${m[3]}-${m[2]}-${m[1]}` : '';
    return dataIsoValida(iso) ? iso : '';
}

function _ativarCampoData(original) {
    const $texto = $('<input type="text" inputmode="numeric" maxlength="10" placeholder="dd/mm/aaaa" autocomplete="off" />');
    const texto = $texto[0];
    const $botao = $(`<button type="button" class="campo-data-botao" aria-label="Abrir calendário" tabindex="-1">${ICONES.calendario}</button>`);
    $(original).wrap('<span class="campo-data"></span>').before($texto).before($botao)
        .addClass('campo-data-original').attr({ tabindex: '-1', 'aria-hidden': 'true' });

    const marcarErro = erro => {
        texto.setCustomValidity(erro ? 'Data inválida. Use dd/mm/aaaa.' : '');
        $texto.attr('aria-invalid', erro ? 'true' : null);
    };
    const mostrar = () => {
        texto.value = formatarData(_valorNativo.get.call(original));
        marcarErro(false);
    };
    const gravar = iso => {
        if (iso !== _valorNativo.get.call(original)) {
            _valorNativo.set.call(original, iso);
            $(original).trigger('input').trigger('change');
        }
    };

    // $('#campo').val(...) nas páginas atualiza também o texto.
    Object.defineProperty(original, 'value', {
        configurable: true,
        get() { return _valorNativo.get.call(this); },
        set(valor) {
            _valorNativo.set.call(this, valor);
            mostrar();
        }
    });
    // Data escolhida no calendário (evento do navegador; os disparados aqui não têm originalEvent).
    $(original).on('input change', evento => { if (evento.originalEvent) mostrar(); })
        .on('focus', () => texto.focus());

    $texto.on('input', () => {
        // Corrigindo no meio do texto, a máscara jogaria o cursor para o fim: espera sair do campo.
        if (texto.selectionStart === texto.value.length) {
            texto.value = mascararData(texto.value);
        }
        marcarErro(false);
        const iso = dataDigitadaParaIso(texto.value);
        if (iso || !texto.value) {
            gravar(iso);
        }
    });
    $texto.on('change', evento => {
        // Só o original avisa a página.
        evento.stopPropagation();
        texto.value = mascararData(texto.value).replace(/^(\d{2}\/\d{2}\/)(\d{2})$/, '$120$2');
        const iso = dataDigitadaParaIso(texto.value);
        marcarErro(Boolean(texto.value) && !iso);
        if (iso || !texto.value) {
            gravar(iso);
        }
    });

    $botao.on('click', () => {
        try {
            original.showPicker();
        } catch (e) {
            // Navegador sem showPicker: continua dando para digitar.
            texto.focus();
        }
    });
    mostrar();
}

// Antes de gravar: data digitada pela metade ou inexistente recebe o foco e a mensagem, e a ação para.
function datasValidas(raiz) {
    const errado = $(raiz).find('.campo-data > input[type="text"]:visible').get()
        .find(campo => campo.value && !dataDigitadaParaIso(campo.value));
    if (!errado) {
        return true;
    }
    errado.setCustomValidity('Data inválida. Use dd/mm/aaaa.');
    $(errado).attr('aria-invalid', 'true');
    errado.reportValidity();
    return false;
}

$(function () {
    $('input[type="date"]').each(function () { _ativarCampoData(this); });
});
