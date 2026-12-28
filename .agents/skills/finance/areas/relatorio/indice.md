# Relatório do extrato

| Tela | JS | Controller | Service |
|------|----|------------|---------|
| `/relatorio` | `pages/relatorio.js` | `RelatorioController` | `RelatorioService` |

## Regras

- Usa os mesmos filtros de `Transacao/Listar` + `semTransferencias`; aceita todos pela query string (é como extrato
  e agenda abrem a tela).
- Blocos: totais, por categoria, mês a mês (a partir de 2 meses), **por dia** e lançamentos.
- **Por dia** inclui os dias marcados "Não tive gastos". Com filtro de conta, categoria, tipo ou busca, eles não
  aparecem: a marca vale para o dia inteiro.
- Previstos da agenda não entram: só o que foi lançado.
- PDF é a impressão do navegador (`@media print`); CSV sai com `;`, vírgula decimal e BOM, só com lançamentos.

## Pegadinhas

- "Vazio" depende de `porDia`, não de `quantidade`: um período só com dias sem gastos ainda tem o que mostrar.
