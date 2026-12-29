# Lançamentos — extrato, importação, transferências e fixos

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/transacoes` | `pages/transacoes.js` + `core/lancamentos.js` | `TransacaoController` | `TransacaoService` | `Transacao` |
| `/importar` | `pages/importar.js` | `ImportacaoController` | `ImportacaoService` + `App.Application/Extratos` | `Transacao` |
| `/transferencia` (`?id=` edita) | `pages/transferencia.js` | `TransacaoController` | `TransacaoService.Transferir`/`AlterarTransferencia` | dois `Transacao` |
| excluir e desfazer | `core/lancamentos.js` | `TransacaoController` | `LancamentoExclusaoService` | `Transacao` |
| `/fixos` | `pages/fixos.js` | `LancamentoFixoController` | `LancamentoFixoService` | `LancamentoFixo` |

## Regras

- Lançamento aceita data passada ou futura; sem data = agora. Um dia pode ter vários.
- A categoria precisa aceitar o tipo (`Ambos` aceita os dois). Valor: `TransacaoService.ValidarValor`.
- **Transferência** = saída + entrada com o mesmo `TransferenciaId`, num único `InsertRange`. As duas
  pontas são editadas (`AlterarTransferencia`) e excluídas juntas; `Alterar` recusa transferência. A descrição ganha
  "(para X)"/"(de X)", retirado ao editar; pagamento de fatura importado não tem esse complemento e continua sem. Fica fora dos totais de entradas/saídas, mas entra no saldo de cada conta.
- **Saldo** = `SaldoInicial` + receitas − despesas até hoje (no cartão, também as próximas parcelas), agregado por `AgregarSaldos` (reaproveite o resultado).
  Lançamento anterior a `Conta.SaldoDesde` (dia em que o saldo foi informado) é só histórico: aparece no extrato, nos
  relatórios e nos totais, mas não muda o saldo (`AntesDoSaldo`). `SaldoDesde` nulo = todos contam. O próprio dia conta.
  No painel, o saldo dos meses anteriores é reconstruído de trás para frente.
- **Fixos:** regras `DiaDoMes`, `DiaUtilDoMes`, `UltimoDiaUtil` e `Semanal` (`Recorrencia` + `CalendarioDiasUteis`).
  Cada ocorrência vencida vira um `Transacao` com `LancamentoFixoId`, à 0h do dia.

- **Extrato paginado:** `Transacao/Listar` devolve `{ itens, quantidade, totalReceitas, totalDespesas }`; os totais são do
  filtro inteiro, não da página. A tela vai até hoje (`semFuturos`); o botão "Futuros" ou uma data final inclui as
  próximas parcelas. "Últimas movimentações" do início também para em hoje.
- **Desfazer exclusão:** `LancamentosExcluidos` (singleton, em memória) guarda a última exclusão de cada usuário por 10 minutos;
  reiniciar a API só tira a opção. Volta com o mesmo `Id`, todas as pontas ou parcelas e o vínculo com a conta a pagar.
- **Repetir hoje:** formulário novo com os dados de outro lançamento e a data atual. Não vale para transferência nem parcela.
- **Lançamento rápido:** "Salvar e adicionar outro" mantém a modal, a data e a conta. Descrição já usada preenche
  categoria e conta (`Transacao/Sugestoes`).
- **Importação:** `Analisar` não grava nada; `Confirmar` recebe só o que o usuário revisou e grava tudo ou nada. O arquivo
  é lido no navegador (UTF-8 ou Windows-1252) e não é guardado. Limite de 1000 movimentações.
- **Leitores de extrato (Strategy):** um `ILeitorExtrato` por `BancoExtrato`. Banco novo: valor no enum, classe em
  `App.Application/Extratos` e registro na DI; a tela lista sozinha (`Importacao/Bancos`). Peça ao usuário o layout (colunas e
  linhas de exemplo). CSV, data, valor e item saem de `LeituraExtrato`. `LeitorExtratoPadrao` é o genérico (OFX ou CSV comum).
- **PicPay:** compra usa só o estabelecimento como descrição (serve à sugestão de categoria); os outros, "tipo - origem/destino".
  Sem identificador no arquivo, usa data + hora + valor. "Troco guardado" entra como saída comum. O layout veio da descrição do
  usuário, sem arquivo real: os nomes das colunas são reconhecidos por aproximação.
- **Pagamento de fatura na importação:** no lugar da categoria (`TransferenciaContaId`); grava as duas pontas, como em
  `Transferir`. "Inverter" refaz a análise na API, porque repetidos dependem do tipo.
- **Repetidos na importação:** mesmo identificador do banco (`IdentificadorBanco`, OFX e PicPay; há banco que repete, por isso
  data, valor e tipo também contam) ou mesma data, valor e tipo na
  conta; cada lançamento existente explica no máximo um item. Vêm desmarcados, e o usuário decide.

## Pegadinhas

- `UltimaOcorrencia` = data até onde já gerou: lançamento excluído pelo usuário não volta, e reativar não gera o
  período pausado. O índice único `(LancamentoFixoId, DataTransacao)` impede duplicar.
- Excluir um fixo mantém os lançamentos e zera o `LancamentoFixoId` deles: passam a contar como digitados
  (inclusive para a marca "Não tive gastos").
- `TransacaoService.Listar` (sem paginar) alimenta agenda, relatório e fatura; `ListarPagina`, o extrato. Mudou filtro ou
  projeção, confira os quatro.
