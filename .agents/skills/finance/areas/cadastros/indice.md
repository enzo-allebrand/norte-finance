# Cadastros e início — contas, categorias e dashboard

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/` | `pages/dashboard.js` | `DashboardController` | `DashboardService` | — |
| `/contas` | `pages/contas.js` | `ContaController` | `ContaService` | `Conta` |
| `/categorias` | `pages/categorias.js` | `CategoriaController` | `CategoriaService`, `RegraCategoriaService` | `Categoria`, `RegraCategoria` |

## Regras

- Cartão de crédito é uma `Conta` com `Tipo = Cartao`: regras em `areas/planejamento/indice.md`.
- Conta ou categoria com lançamentos ou fixos não pode ser excluída (o service avisa; a FK `Restrict` garante).
- Categoria tem natureza Receita, Despesa ou Ambos.
- A categoria "Transferência" é criada sozinha na primeira transferência sem categoria informada.
- Totais do início não contam transferências nem lançamentos futuros; o saldo total não inclui cartões.
- **Cofrinho** é uma `Conta` com `Tipo = Cofrinho`: entra no saldo total e só recebe ou devolve dinheiro por transferência
  (`ContaService.RecusarCofrinho`).
- **Rendimento** (`CofrinhoService.Render`, `CofrinhoWorker`): taxa diária do CDI publicada pelo Banco Central (SGS, série 12,
  guardada em `TaxaCdi`) × `PercentualCdi`, sobre o saldo do fim do dia, até ontem. Um lançamento por mês, atualizado a cada
  dia; a fração de centavo fica em `RendimentoPendente`. Dia ainda sem taxa espera, sem ser pulado. É bruto: sem IR nem IOF.
- **Ajustar saldo** lança a diferença para o valor que o banco mostra e recomeça o rendimento a partir de hoje.
- **Troco** (`Troco`): (próximo real − valor) × 1 a 10, da conta escolhida para o cofrinho, só se a despesa já muda o saldo das
  duas contas. Uma conta alimenta um cofrinho só. O par aponta para a despesa (`TrocoDeId`): sai e volta com ela, e é
  refeito se o valor, a conta, o tipo ou a data mudar.
- "Precisa de atenção" reúne contas vencendo e limites a partir de 80%; some quando não há nada.
