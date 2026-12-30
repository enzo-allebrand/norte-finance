# Relatório e painel

| Tela | JS | Controller | Service |
|------|----|------------|---------|
| `/relatorio` | `pages/relatorio.js` | `RelatorioController` | `RelatorioService` |
| `/painel` | `pages/painel.js` + `core/graficos.js` | `PainelController` | `PainelService`, `EstimativaService` |

## Relatório — regras

- Usa os mesmos filtros de `Transacao/Listar` + `semTransferencias`; aceita todos pela query string (é como extrato
  e agenda abrem a tela).
- Blocos: totais, por categoria, mês a mês (a partir de 2 meses), **por dia** e lançamentos.
- **Por dia** inclui os dias marcados "Não tive gastos". Com filtro de conta, categoria, tipo ou busca, eles não
  aparecem: a marca vale para o dia inteiro.
- Previstos da agenda não entram: só o que foi lançado.
- **PDF** é montado no aparelho (`core/pdf-relatorio.js`, jsPDF) e aberto em `core/visualizador-pdf.js` (pdf.js), com Salvar e
  Compartilhar. As bibliotecas ficam em `wwwroot/lib` e só são baixadas no primeiro uso. No app da Tela de Início do iPhone,
  `window.print()` e download não funcionam: `salvarArquivo` (`functions.js`) abre o painel de compartilhar. Vale para o CSV.
- A fonte do PDF só tem alfabeto latino: `textoPdf` retira emoji e troca travessões.
- `pdf.min.js` e `pdf.worker.min.js` são os `.mjs` da pasta `legacy` renomeados, para o servidor entregar como JavaScript.
- CSV sai com `;`, vírgula decimal e BOM, só com lançamentos.

## Painel — regras

- Período de 1 a 24 meses, sempre até o mês atual. Fora dos números: transferências e datas futuras.
- `PainelService` soma no banco; a tela não recebe o extrato inteiro.
- **Gasto estimado** (`EstimativaService`, nada é gravado) = fixos do mês (lançados + previstos) + faturas que **vencem** no
  mês + contas a pagar (as mensais se repetem nos meses seguintes; as vencidas e não pagas entram no mês atual). O que é pago com cartão conta só pela fatura, para
  não somar duas vezes. Gasto avulso fora do cartão não entra.
- Gráficos são SVG próprio (`desenharGrafico`: barras ou linhas), sem biblioteca. Cores nos tokens `--serie-*` do
  `site.css`, validadas para daltonismo nos dois temas: não troque no olho.
- Todo gráfico tem dica no mouse, toque e teclado, e "Ver em tabela".

## Pegadinhas

- "Vazio" depende de `porDia`, não de `quantidade`: um período só com dias sem gastos ainda tem o que mostrar.
