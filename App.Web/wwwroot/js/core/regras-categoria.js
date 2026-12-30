// Modal da regra de categoria automática (_ModalRegraCategoria.cshtml). A página decide o que fazer depois de salvar.
const formRegra = { id: null, aoSalvar: null };

// aoSalvar(retorno, regra { texto, categoriaId }): async.
function configurarFormRegra(aoSalvar) {
    formRegra.aoSalvar = aoSalvar;
    $('#modalRegra [data-fechar-modal]').on('click', () => fecharModal('#modalRegra'));
    $('#formRegra').on('submit', function (evento) {
        evento.preventDefault();
        salvarRegra();
    });
}

// regra: { id (null = nova), texto, categoriaId }
function abrirFormRegra(regra, categorias) {
    formRegra.id = regra.id || null;
    limparAlertas('#alertasRegra');
    $('#tituloModalRegra').text(formRegra.id ? 'Editar regra' : 'Nova regra');
    $('#regraTexto').val((regra.texto || '').slice(0, 100));
    $('#regraCategoriaId').html(htmlOpcoes(categorias));
    if (regra.categoriaId) {
        $('#regraCategoriaId').val(String(regra.categoriaId));
    }
    abrirModal('#modalRegra');
}

async function salvarRegra() {
    const regra = { texto: $('#regraTexto').val().trim(), categoriaId: numeroOuNulo($('#regraCategoriaId').val()) };
    if (regra.texto.length < 2 || !regra.categoriaId) {
        mostrarAlerta('#alertasRegra', 'error', 'Informe ao menos 2 letras da descrição e a categoria.');
        return;
    }
    const id = formRegra.id;
    await salvarNoModal({
        modal: '#modalRegra',
        alertas: '#alertasRegra',
        gravar: () => id ? RegraCategoria_Alterar(id, regra) : RegraCategoria_Incluir(regra),
        aoSalvar: retorno => formRegra.aoSalvar(retorno, regra),
        erro: 'Não foi possível salvar a regra.'
    });
}
