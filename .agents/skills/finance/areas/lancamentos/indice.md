# Lançamentos — extrato, transferências e fixos

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/transacoes` | `pages/transacoes.js` + `core/lancamentos.js` | `TransacaoController` | `TransacaoService` | `Transacao` |
| `/transferencia` | `pages/transferencia.js` | `TransacaoController` | `TransacaoService.Transferir` | dois `Transacao` |
| `/fixos` | `pages/fixos.js` | `LancamentoFixoController` | `LancamentoFixoService` | `LancamentoFixo` |

## Regras

- Lançamento aceita data passada ou futura; sem data = agora. Um dia pode ter vários.
- A categoria precisa aceitar o tipo (`Ambos` aceita os dois). Valor: `TransacaoService.ValidarValor`.
- **Transferência** = saída + entrada com o mesmo `TransferenciaId`, num único `InsertRange`. Não é editável e as
  duas pontas são excluídas juntas. Fica fora dos totais de entradas/saídas, mas entra no saldo de cada conta.
- **Saldo** = `SaldoInicial` + receitas − despesas, agregado por `AgregarSaldos` (reaproveite o resultado).
- **Fixos:** regras `DiaDoMes`, `DiaUtilDoMes`, `UltimoDiaUtil` e `Semanal` (`Recorrencia` + `CalendarioDiasUteis`).
  Cada ocorrência vencida vira um `Transacao` com `LancamentoFixoId`, à 0h do dia.

## Pegadinhas

- `UltimaOcorrencia` = data até onde já gerou: lançamento excluído pelo usuário não volta, e reativar não gera o
  período pausado. O índice único `(LancamentoFixoId, DataTransacao)` impede duplicar.
- Excluir um fixo mantém os lançamentos e zera o `LancamentoFixoId` deles: passam a contar como digitados
  (inclusive para a marca "Não tive gastos").
- `Transacao/Listar` alimenta extrato, agenda e relatório: mudou filtro ou projeção, confira os três.
