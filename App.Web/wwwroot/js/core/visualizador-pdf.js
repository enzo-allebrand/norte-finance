// Mostra um PDF dentro do app, com Salvar e Compartilhar. O pdf.js (lib/pdfjs) só é baixado no primeiro uso.
const visualizadorPdf = { arquivo: null, documento: null, observador: null };

$(function () {
    $('#modalPdf [data-fechar-modal]').on('click', () => fecharModal('#modalPdf'));
    $('#modalPdf').on('modal:fechado', liberarPdf);
    $('#btnSalvarPdf').on('click', () => salvarArquivo(visualizadorPdf.arquivo));
    $('#btnCompartilharPdf').on('click', () => compartilharArquivo(visualizadorPdf.arquivo));
});

function liberarPdf() {
    if (visualizadorPdf.observador) {
        visualizadorPdf.observador.disconnect();
    }
    if (visualizadorPdf.documento) {
        visualizadorPdf.documento.loadingTask.destroy();
    }
    Object.assign(visualizadorPdf, { arquivo: null, documento: null, observador: null });
    $('#paginasPdf').empty();
}

// arquivo: File.
async function abrirPdf(arquivo) {
    liberarPdf();
    limparAlertas('#alertasPdf');
    visualizadorPdf.arquivo = arquivo;
    $('#btnCompartilharPdf').oculto(!podeCompartilhar(arquivo));
    $('#paginasPdf').html('<div class="loading-state"><span class="spinner"></span><span>Abrindo...</span></div>');
    abrirModal('#modalPdf');

    try {
        const pdfjs = await import('/lib/pdfjs/pdf.min.js');
        pdfjs.GlobalWorkerOptions.workerSrc = '/lib/pdfjs/pdf.worker.min.js';
        const documento = await pdfjs.getDocument({ data: await arquivo.arrayBuffer(), isEvalSupported: false }).promise;
        if (visualizadorPdf.arquivo !== arquivo) {
            documento.loadingTask.destroy();
            return;
        }
        visualizadorPdf.documento = documento;
        await montarPaginas(documento);
    } catch (erro) {
        if (visualizadorPdf.arquivo === arquivo) {
            $('#paginasPdf').empty();
            mostrarAlerta('#alertasPdf', 'warning', 'Não foi possível mostrar o PDF aqui, mas ele está pronto para salvar ou compartilhar.');
        }
    }
}

// Só as páginas visíveis são desenhadas: o iPhone limita a memória de imagem, e um extrato longo passaria do limite.
async function montarPaginas(documento) {
    const primeira = (await documento.getPage(1)).getViewport({ scale: 1 });
    const $paginas = $('#paginasPdf').empty();
    for (let numero = 1; numero <= documento.numPages; numero++) {
        $('<canvas class="pdf-pagina" role="img"></canvas>')
            .attr({ 'data-pagina': numero, 'aria-label': `Página ${numero} de ${documento.numPages}` })
            .css('aspect-ratio', `${primeira.width} / ${primeira.height}`)
            .appendTo($paginas);
    }

    visualizadorPdf.observador = new IntersectionObserver(entradas => entradas.forEach(entrada => {
        const canvas = entrada.target;
        if (entrada.isIntersecting) {
            desenharPagina(documento, canvas);
        } else {
            canvas.dataset.visivel = '';
            if (!canvas.dataset.desenhando) {
                canvas.width = canvas.height = 0;
            }
        }
    }), { root: $paginas[0], rootMargin: '400px 0px' });
    $paginas.children().each((_, canvas) => visualizadorPdf.observador.observe(canvas));
}

async function desenharPagina(documento, canvas) {
    canvas.dataset.visivel = '1';
    if (canvas.dataset.desenhando) {
        return;
    }
    canvas.dataset.desenhando = '1';
    try {
        const pagina = await documento.getPage(Number(canvas.dataset.pagina));
        const largura = canvas.clientWidth * Math.min(window.devicePixelRatio || 1, 2);
        const viewport = pagina.getViewport({ scale: largura / pagina.getViewport({ scale: 1 }).width });
        canvas.width = Math.floor(viewport.width);
        canvas.height = Math.floor(viewport.height);
        await pagina.render({ canvasContext: canvas.getContext('2d'), canvas, viewport }).promise;
    } catch (erro) {
        // Fechado no meio do desenho.
    } finally {
        canvas.dataset.desenhando = '';
        if (!canvas.dataset.visivel) {
            canvas.width = canvas.height = 0;
        }
    }
}
