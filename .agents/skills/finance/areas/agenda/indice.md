# Agenda de gastos, lembretes e notificações

| Tela | JS | Controller | Service | Entidade |
|------|----|------------|---------|----------|
| `/agenda` | `pages/agenda.js` + `core/lancamentos.js` | `AgendaController` | `AgendaService` | `DiaSemGasto` (+ `Transacao`) |
| `/lembretes` | `pages/lembretes.js` + `core/notificacoes.js` | `LembreteController` | `LembreteService` | `LembreteConfiguracao`, `InscricaoPush` |

Envio: `LembreteWorker` → `LembreteService.EnviarPendentes` → `IPushSender` (`App.Infrastructure/Push/WebPushSender`)
→ serviço de push do navegador → `wwwroot/sw.js`.

## Agenda — regras

- **É o extrato visto por dia**, não um cadastro separado: incluir, editar e excluir usam o `TransacaoController` e
  afetam o saldo. Transferências ficam de fora.
- Dia sem lançamento fica vazio; nada é gravado.
- **Fixos:** os já gerados aparecem com a etiqueta "Fixo". Os futuros são "Previsto": calculados na consulta a
  partir de `ProximaOcorrencia`, nunca gravados e fora do total de gastos e do relatório.
- **Contas a pagar** pendentes também aparecem como previstas, no dia do vencimento, com a etiqueta "A pagar".
- **"Não tive gastos"** grava só a marca `DiaSemGasto`, até hoje. É recusada se houver despesa digitada; despesa de
  fixo e parcela que não seja a primeira não impedem.
- Despesa digitada depois **prevalece** sobre a marca. Isso é calculado em `AgendaService.DiasSemGastos` (também
  usado no relatório): a marca continua no banco e volta a valer se a despesa for excluída.
- `?data=aaaa-mm-dd` abre no dia; `novo=1` abre o formulário (com "Não tive gastos" dentro) e `semGastos=1` marca o dia. São
  os links da notificação; os dois últimos saem da URL ao abrir, para não repetir ao atualizar.

## Lembretes — regras

- Sai **todos os dias** no horário escolhido (Brasília; padrão 20:00), mesmo com lançamentos já registrados: nesse caso
  pergunta se faltou algum. Com `LembrarSempre` desligado (opção da tela, padrão ligado), não sai no dia que já tem lançamento
  do usuário ou a marca "Não tive gastos"; fixo, transferência e parcela seguinte não contam.
- No máximo um por dia: `UltimoEnvio` é gravado **antes** do envio. Uma falha pode perder o lembrete do dia, mas
  nunca repeti-lo. Horário que já passou começa a valer no dia seguinte;
  trocar para um ainda à frente vale hoje, mesmo que o anterior já tenha saído.
- O primeiro aparelho ativado liga o lembrete; ativar outro não religa quem desligou.
- Até 10 aparelhos por usuário. `Endpoint` é único: outro usuário ativando no mesmo navegador assume a inscrição.
- Resposta 404/410 do serviço de push → a inscrição é apagada.
- O toque abre o formulário do dia. Os botões "Registrar gasto" e "Não tive gastos" aparecem no Android e no computador; o
  iPhone não mostra botões. "Não tive gastos" abre a agenda para marcar: o service worker não tem a sessão.
- O texto cita contas a pagar faltando 5, 3 e 1 dia (`LembreteService.DiasDeAviso`), no vencimento e vencidas, sem valores
  nem nomes. É a mesma notificação do dia: sai mesmo no dia já registrado, mas não com o lembrete desligado.

## Notificações e PWA — regras

- Configuração `WebPush` (`PublicKey`, `PrivateKey`, `Subject`), gerada com `npx web-push generate-vapid-keys`. Sem
  chaves, o app funciona e o lembrete fica desativado; com chaves inválidas, a API não sobe.
- **Trocar as chaves desativa todos os aparelhos.**
- **iPhone/iPad:** só com iOS 16.4+ e o app aberto pelo ícone da Tela de Início, em qualquer navegador.
  **Android:** funciona com ou sem instalar.
- `sw.js` fica na raiz (escopo do site) e **não faz cache**, para nunca servir tela antiga.

## Pegadinhas

- O pedido de permissão tem de ser a primeira espera do clique: o Safari ignora se houver outro `await` antes.
- O navegador pode perder a inscrição; `renovarInscricaoSePerdida` (layout) refaz uma vez por sessão, usando o
  endpoint guardado em `norte_push_endpoint`.
- Push exige HTTPS ou `localhost`.
- Teste automatizado do recebimento: use o Edge (`channel='msedge'`) sem a flag `--disable-background-networking` e com
  a permissão gravada no perfil (`grant_permissions` não vale para o serviço de push, que cancela a inscrição). No
  Chrome automatizado o FCM aceita o envio, mas a mensagem não chega.
