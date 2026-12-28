// Gráficos em SVG, sem biblioteca. Barras agrupadas ou linhas, um eixo só, com legenda (2 ou mais séries), dica ao
// passar o mouse, tocar ou usar as setas do teclado, e a mesma informação em tabela.
// As cores vêm de variáveis do site.css (--serie-*), conferidas para daltonismo e contraste nos dois temas.
const ALTURA_GRAFICO = 220;
const MARGEM_GRAFICO = { topo: 12, direita: 14, base: 26 };
const _formatoEixo = new Intl.NumberFormat('pt-BR', { notation: 'compact', maximumFractionDigits: 1 });
const _formatoEixoInteiro = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 });

// dados: { forma: "barras" | "linhas", descricao, rotuloEixo, rotulos (curtos, do eixo), titulos (da dica e da tabela),
//          series: [{ nome, cor (CSS), valores }] }. Série pode ter menos valores que rótulos (mês em andamento).
function desenharGrafico(seletor, dados) {
    const $area = $(seletor);
    const elemento = $area[0];
    const legenda = dados.series.length < 2 ? '' : `<div class="grafico-legenda">${dados.series.map(s =>
        `<span><i class="grafico-chave ${dados.forma}" style="background: ${s.cor}"></i>${escaparHTML(s.nome)}</span>`).join('')}</div>`;

    $area.addClass('grafico').html(`${legenda}<div class="grafico-desenho"></div>${_tabelaGrafico(dados)}`);
    const desenho = $area.find('.grafico-desenho')[0];
    _pintarGrafico(desenho, dados);

    if (elemento._observador) {
        elemento._observador.disconnect();
    }
    let largura = desenho.clientWidth;
    elemento._observador = new ResizeObserver(() => {
        if (desenho.clientWidth !== largura) {
            largura = desenho.clientWidth;
            _pintarGrafico(desenho, dados);
        }
    });
    elemento._observador.observe(desenho);
}

function _tabelaGrafico(dados) {
    const linhas = dados.titulos.map((titulo, i) => `<tr><td>${escaparHTML(titulo)}</td>${dados.series.map(s =>
        `<td class="num">${s.valores[i] === undefined ? '-' : formatarMoeda(s.valores[i])}</td>`).join('')}</tr>`).join('');
    return `
        <details class="mais-opcoes grafico-tabela">
            <summary>Ver em tabela</summary>
            <div class="tabela-wrap">
                <table class="tabela-relatorio">
                    <thead><tr><th>${escaparHTML(dados.rotuloEixo)}</th>${dados.series.map(s => `<th class="num">${escaparHTML(s.nome)}</th>`).join('')}</tr></thead>
                    <tbody>${linhas}</tbody>
                </table>
            </div>
        </details>`;
}

// Limites e passo "redondos" (1, 2, 2,5 ou 5 vezes potência de 10), sempre incluindo o zero.
function _escalaGrafico(series) {
    const valores = series.flatMap(s => s.valores.map(Number));
    const minimo = Math.min(0, ...valores);
    const maximo = Math.max(0, ...valores);
    const bruto = (maximo - minimo || 1) / 4;
    const base = 10 ** Math.floor(Math.log10(bruto));
    const passo = [1, 2, 2.5, 5, 10].find(m => m * base >= bruto) * base;
    const inicio = Math.floor(minimo / passo) * passo;
    const fim = Math.max(Math.ceil(maximo / passo) * passo, inicio + passo);
    const marcas = [];
    for (let i = 0; inicio + i * passo <= fim + passo / 2; i++) {
        marcas.push(inicio + i * passo);
    }
    return { inicio, fim, marcas };
}

function _pintarGrafico(desenho, dados) {
    const largura = desenho.clientWidth;
    if (!largura) {
        return;
    }

    const quantidade = dados.rotulos.length;
    const escala = _escalaGrafico(dados.series);
    const formato = Math.max(Math.abs(escala.inicio), Math.abs(escala.fim)) >= 10000 ? _formatoEixo : _formatoEixoInteiro;
    const textos = escala.marcas.map(m => formato.format(m));
    const esquerda = Math.max(...textos.map(t => t.length)) * 6.6 + 10;
    const larguraPlano = largura - esquerda - MARGEM_GRAFICO.direita;
    const alturaPlano = ALTURA_GRAFICO - MARGEM_GRAFICO.topo - MARGEM_GRAFICO.base;
    const faixa = larguraPlano / quantidade;
    const x = i => esquerda + faixa * (i + 0.5);
    const y = v => MARGEM_GRAFICO.topo + alturaPlano * (1 - (v - escala.inicio) / (escala.fim - escala.inicio));

    const grade = escala.marcas.map((m, i) => `
        <line class="${m === 0 ? 'grafico-zero' : 'grafico-grade'}" x1="${esquerda}" x2="${largura - MARGEM_GRAFICO.direita}" y1="${y(m)}" y2="${y(m)}" />
        <text x="${esquerda - 8}" y="${y(m) + 4}" text-anchor="end">${textos[i]}</text>`).join('');
    const salto = Math.ceil(Math.max(...dados.rotulos.map(r => r.length)) * 7 + 10) / faixa;
    const pular = Math.max(1, Math.ceil(salto));
    const eixo = dados.rotulos.map((r, i) => i % pular ? '' :
        `<text x="${x(i)}" y="${ALTURA_GRAFICO - 6}" text-anchor="middle">${escaparHTML(r)}</text>`).join('');

    desenho.innerHTML = `
        <svg width="${largura}" height="${ALTURA_GRAFICO}" role="img" tabindex="0" aria-label="${escaparHTML(dados.descricao)}. Use as setas para ler os valores.">
            ${grade}${eixo}
            <line class="grafico-cursor" y1="${MARGEM_GRAFICO.topo}" y2="${MARGEM_GRAFICO.topo + alturaPlano}" visibility="hidden" />
            ${dados.forma === 'barras' ? _barrasGrafico(dados, x, y, faixa) : _linhasGrafico(dados, x, y)}
        </svg>
        <div class="grafico-dica" role="status" hidden></div>`;
    _ligarDica(desenho, dados, { x, faixa, esquerda, largura, quantidade });
}

function _barrasGrafico(dados, x, y, faixa) {
    const series = dados.series.length;
    const espessura = Math.max(2, Math.min(24, (faixa * 0.7 - 2 * (series - 1)) / series));
    const total = espessura * series + 2 * (series - 1);
    return dados.rotulos.map((_, i) => `<g data-indice="${i}">${dados.series.map((s, n) => {
        const valor = Number(s.valores[i] || 0);
        const altura = y(0) - y(valor);
        if (altura <= 0) {
            return '';
        }
        // Ponta arredondada, base reta.
        const raio = Math.min(4, altura, espessura / 2);
        const inicio = x(i) - total / 2 + n * (espessura + 2);
        const topo = y(valor);
        return `<path style="fill: ${s.cor}" d="M${inicio},${y(0)} V${topo + raio} q0,${-raio} ${raio},${-raio} H${inicio + espessura - raio} q${raio},0 ${raio},${raio} V${y(0)} Z" />`;
    }).join('')}</g>`).join('');
}

function _linhasGrafico(dados, x, y) {
    return dados.series.filter(s => s.valores.length > 0).map(s => {
        const ultimo = s.valores.length - 1;
        const pontos = s.valores.map((v, i) => `${x(i)},${y(Number(v))}`).join(' ');
        return `<polyline class="grafico-linha" style="stroke: ${s.cor}" points="${pontos}" />
            <circle class="grafico-ponto" style="fill: ${s.cor}" cx="${x(ultimo)}" cy="${y(Number(s.valores[ultimo]))}" r="5" />`;
    }).join('');
}

// Uma dica com todas as séries da posição mais próxima do ponteiro.
function _ligarDica(desenho, dados, { x, faixa, esquerda, largura, quantidade }) {
    const svg = desenho.querySelector('svg');
    const dica = desenho.querySelector('.grafico-dica');
    const cursor = desenho.querySelector('.grafico-cursor');
    let atual = null;

    const esconder = () => {
        atual = null;
        dica.hidden = true;
        cursor.setAttribute('visibility', 'hidden');
        svg.querySelectorAll('[data-indice]').forEach(g => g.classList.remove('apagada'));
    };
    const mostrar = indice => {
        atual = Math.min(quantidade - 1, Math.max(0, indice));
        const linhas = dados.series.filter(s => s.valores[atual] !== undefined).map(s =>
            `<span class="grafico-dica-linha"><i style="background: ${s.cor}"></i><strong>${formatarMoeda(s.valores[atual])}</strong> ${escaparHTML(s.nome)}</span>`);
        dica.innerHTML = `<span>${escaparHTML(dados.titulos[atual])}</span>${linhas.join('')}`;
        dica.hidden = false;
        dica.style.left = `${Math.min(Math.max(0, x(atual) - dica.offsetWidth / 2), largura - dica.offsetWidth)}px`;
        if (dados.forma === 'linhas') {
            cursor.setAttribute('x1', x(atual));
            cursor.setAttribute('x2', x(atual));
            cursor.setAttribute('visibility', 'visible');
        }
        svg.querySelectorAll('[data-indice]').forEach(g => g.classList.toggle('apagada', Number(g.dataset.indice) !== atual));
    };

    const seguir = evento => mostrar(Math.floor((evento.clientX - svg.getBoundingClientRect().left - esquerda) / faixa));
    svg.addEventListener('pointermove', seguir);
    svg.addEventListener('pointerdown', seguir);
    svg.addEventListener('pointerleave', esconder);
    svg.addEventListener('blur', esconder);
    svg.addEventListener('keydown', evento => {
        const passo = { ArrowLeft: -1, ArrowRight: 1 }[evento.key];
        if (passo) {
            evento.preventDefault();
            mostrar(atual === null ? (passo > 0 ? 0 : quantidade - 1) : atual + passo);
        }
    });
}
