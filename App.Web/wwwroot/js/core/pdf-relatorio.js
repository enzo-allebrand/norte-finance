// Monta o PDF do relatório do extrato no próprio aparelho (lib/jspdf, baixada no primeiro uso). Nada vai para o servidor.
const CORES_PDF = Object.freeze({ texto: [22, 29, 38], suave: [90, 100, 112], azul: [30, 64, 175], linha: [222, 226, 232], positivo: [21, 128, 61], negativo: [185, 28, 28] });

function _carregarScript(src) {
    return new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = src;
        script.onload = resolve;
        script.onerror = () => {
            script.remove();
            reject(new Error(`Falha ao carregar ${src}`));
        };
        document.head.appendChild(script);
    });
}

async function carregarBibliotecaPdf() {
    if (!window.jspdf) {
        await _carregarScript('/lib/jspdf/jspdf.umd.min.js');
    }
    if (!window.jspdf.jsPDF.API.autoTable) {
        await _carregarScript('/lib/jspdf/jspdf.plugin.autotable.min.js');
    }
}

// A fonte padrão do PDF só tem o alfabeto latino: emoji e símbolos sairiam como lixo.
function textoPdf(valor) {
    return String(valor ?? '').normalize('NFC').replace(/[\u00A0\u2007\u202F]/g, ' ').replace(/[‐‑‒–—−]/g, '-').replace(/[‘’]/g, "'").replace(/[“”]/g, '"')
        .replace(/[^\n\x20-\x7E\u00A1-\u00FF]/gu, '').replace(/ {2,}/g, ' ').trim();
}

// r: relatório da API. filtros: textos já prontos. Devolve um File.
async function gerarPdfRelatorio(r, filtros, nomeArquivo) {
    await carregarBibliotecaPdf();
    const doc = new window.jspdf.jsPDF({ unit: 'mm', format: 'a4' });
    const margem = 14;
    const largura = doc.internal.pageSize.getWidth();
    const altura = doc.internal.pageSize.getHeight();
    doc.setProperties({ title: 'Relatório do extrato', creator: 'Norte' });

    doc.setFont('helvetica', 'bold').setFontSize(11).setTextColor(...CORES_PDF.azul).text('Norte', margem, 16);
    doc.setFontSize(16).setTextColor(...CORES_PDF.texto).text('Relatório do extrato', margem, 24);
    doc.setFont('helvetica', 'normal').setFontSize(9).setTextColor(...CORES_PDF.suave);
    doc.text(`Gerado em ${formatarDataHora(r.geradoEm)}`, largura - margem, 16, { align: 'right' });
    const linhasFiltro = doc.splitTextToSize(textoPdf(filtros.join('  |  ')), largura - margem * 2);
    doc.text(linhasFiltro, margem, 30);
    let y = 30 + linhasFiltro.length * 4 + 4;

    const colunas = [['Entradas', r.totalReceitas, CORES_PDF.positivo], ['Saídas', -r.totalDespesas, CORES_PDF.negativo],
        ['Saldo do período', r.saldo, r.saldo < 0 ? CORES_PDF.negativo : CORES_PDF.texto]];
    colunas.forEach(([rotulo, valor, cor], i) => {
        const x = margem + i * ((largura - margem * 2) / 3);
        doc.setFont('helvetica', 'normal').setFontSize(9).setTextColor(...CORES_PDF.suave).text(rotulo, x, y);
        doc.setFont('helvetica', 'bold').setFontSize(13).setTextColor(...cor).text(textoPdf(formatarMoeda(valor)), x, y + 6);
    });
    y += 16;

    // numericas: índices alinhados à direita.
    const tabela = (titulo, cabecalho, linhas, numericas, extras = {}) => {
        if (linhas.length === 0) {
            return;
        }
        // Título nunca fica sozinho no fim da página.
        if (y > altura - 40) {
            doc.addPage();
            y = 18;
        }
        doc.setFont('helvetica', 'bold').setFontSize(11).setTextColor(...CORES_PDF.texto).text(titulo, margem, y);
        doc.autoTable({
            startY: y + 2.5,
            margin: { left: margem, right: margem, top: 16, bottom: 16 },
            head: [cabecalho],
            body: linhas.map(l => l.map(textoPdf)),
            theme: 'plain',
            styles: { font: 'helvetica', fontSize: 8.5, cellPadding: { top: 1.4, bottom: 1.4, left: 1, right: 1 }, textColor: CORES_PDF.texto, lineColor: CORES_PDF.linha, lineWidth: { bottom: 0.1 }, overflow: 'linebreak' },
            headStyles: { fontStyle: 'bold', textColor: CORES_PDF.suave },
            columnStyles: Object.fromEntries(numericas.map(i => [i, { halign: 'right', cellWidth: 30 }])),
            didParseCell: celula => {
                if (celula.section === 'head' && numericas.includes(celula.column.index)) {
                    celula.cell.styles.halign = 'right';
                }
            },
            rowPageBreak: 'avoid',
            ...extras
        });
        y = doc.lastAutoTable.finalY + 9;
    };

    const categorias = tipo => r.porCategoria.filter(c => c.tipo === tipo).map(c => [c.categoria, formatarPercentual(c.percentual), formatarMoeda(c.total)]);
    tabela('Saídas por categoria', ['Categoria', '%', 'Total'], categorias('D'), [1, 2]);
    tabela('Entradas por categoria', ['Categoria', '%', 'Total'], categorias('R'), [1, 2]);
    const colunasTotais = ['Entradas', 'Saídas', 'Saldo'];
    if (r.porMes.length > 1) {
        tabela('Mês a mês', ['Mês', ...colunasTotais], r.porMes.map(m => [formatarMesAno(m.mes), ...[m.receitas, m.despesas, m.saldo].map(formatarMoeda)]), [1, 2, 3]);
    }
    tabela('Por dia', ['Dia', ...colunasTotais],
        r.porDia.map(d => [formatarData(d.data) + (d.semGastos ? ' (sem gastos)' : ''), ...[d.receitas, d.despesas, d.saldo].map(formatarMoeda)]), [1, 2, 3]);
    tabela(`Lançamentos (${r.quantidade})`, ['Data', 'Descrição', 'Categoria', 'Conta', 'Valor'],
        r.lancamentos.map(t => [formatarData(t.dataTransacao), t.descricao, t.categoriaDescricao, t.contaDescricao, valorComSinal(t.tipo, t.valor)]), [4],
        { columnStyles: { 0: { cellWidth: 20 }, 2: { cellWidth: 32 }, 3: { cellWidth: 32 }, 4: { cellWidth: 28, halign: 'right' } } });

    const paginas = doc.getNumberOfPages();
    for (let i = 1; i <= paginas; i++) {
        doc.setPage(i);
        doc.setFont('helvetica', 'normal').setFontSize(8).setTextColor(...CORES_PDF.suave).text(`${i} de ${paginas}`, largura - margem, altura - 8, { align: 'right' });
    }
    return new File([doc.output('blob')], nomeArquivo, { type: 'application/pdf' });
}
