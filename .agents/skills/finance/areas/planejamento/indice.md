# Cartão e planejamento — fatura, parcelas, contas a pagar e limites

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/contas/fatura?contaId=` | `pages/fatura.js` | `FaturaController` | `FaturaService` | — (calculada) |
| `/contas-a-pagar` | `pages/contas-pagar.js` | `ContaPagarController` | `ContaPagarService` | `ContaPagar` |
| `/orcamento` | `pages/orcamento.js` | `OrcamentoController` | `OrcamentoService` | `Orcamento` |

O cadastro do cartão fica em `/contas` (`Conta` com `Tipo = Cartao`, `Limite`, `DiaFechamento`, `DiaVencimento`).

## Cartão — regras

- **A compra é gasto no dia da compra; pagar a fatura não é gasto de novo.** O pagamento é uma transferência da conta
  para o cartão, e transferência fica fora dos totais.
- Cartão não entra no saldo total e não pode ser origem de transferência. Só conta comum paga fatura (cofrinho, não).
- **Fatura não é gravada:** `FaturaService` calcula pelos lançamentos. Compra no dia do fechamento já vai para a próxima.
  Pagamentos quitam da fatura mais antiga para a mais nova.
- **Parcelas** (só despesa no cartão, até 48): uma `Transacao` por mês com o mesmo `ParcelamentoId`; os centavos que
  sobram ficam na primeira. Uma por fatura, sempre: em mês curto a data é ajustada (`DataDaParcela`). Todas ocupam o limite na hora. Excluir uma exclui a compra inteira.
- Parcela futura não conta como gasto até a data dela, exceto no limite da categoria, que olha o mês inteiro.

## Contas a pagar — regras

- Diferente do fixo, que se lança sozinho: aqui o usuário confirma em "Pagar", e só então nasce o lançamento.
- Paga = tem `TransacaoId`. Excluir o lançamento no extrato devolve a conta para pendente.
- Mensal: ao pagar, cria a do mês seguinte uma vez só (`ProximaGerada`). `DiaVencimento` guarda o dia original: 31 vira
  28 em fevereiro e volta a 31 em março.
- Pendente aparece no início ("Precisa de atenção"), na agenda (como previsto) e no lembrete (5, 3 e 1 dia antes, no dia e depois de vencida).
- Categoria usada em conta a pagar não pode ser excluída. Com limite ou conta a pagar, não pode virar só "Receita".

## Limites — regras

- Um valor por categoria de despesa, igual todo mês. O início avisa a partir de 80%.

## Pegadinhas

- `ContaPagar.Versao` (`xmin`) impede que dois cliques em "Pagar" gerem dois lançamentos.
- Saldo do cartão é negativo quando há dívida: limite disponível = `Limite + saldo`.
