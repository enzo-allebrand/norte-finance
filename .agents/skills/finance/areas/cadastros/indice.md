# Cadastros e início — contas, categorias e dashboard

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/` | `pages/dashboard.js` | `DashboardController` | `DashboardService` | — |
| `/contas` | `pages/contas.js` | `ContaController` | `ContaService` | `Conta` |
| `/categorias` | `pages/categorias.js` | `CategoriaController` | `CategoriaService` | `Categoria` |

## Regras

- Cartão de crédito é uma `Conta` com `Tipo = Cartao`: regras em `areas/planejamento/indice.md`.
- Conta ou categoria com lançamentos ou fixos não pode ser excluída (o service avisa; a FK `Restrict` garante).
- Categoria tem natureza Receita, Despesa ou Ambos.
- A categoria "Transferência" é criada sozinha na primeira transferência sem categoria informada.
- Totais do início não contam transferências nem lançamentos futuros; o saldo total não inclui cartões.
- "Precisa de atenção" reúne contas vencendo e limites a partir de 80%; some quando não há nada.
