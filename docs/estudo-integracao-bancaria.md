# Estudo: entrada automática de movimentações bancárias no Norte

> Consulta feita em **22/12/2026**. Preços, planos e termos de agregadores mudam com frequência. Os itens marcados com **(verificar)** não puderam ser confirmados em fonte oficial durante a pesquisa. Nenhum endpoint ou preço foi inventado: quando algo não foi encontrado, está dito explicitamente.

## Resumo executivo

- Uma pessoa física **não consegue** se conectar direto às APIs do Open Finance Brasil: só instituições autorizadas pelo Banco Central participam como receptoras de dados.
- O caminho "oficial" para PF é passar por um **agregador** (Pluggy, Belvo etc.). Os planos comerciais custam de R$ 2.500/mês (Pluggy) a US$ 1.000/mês (Belvo), o que é inviável para uso pessoal.
- A exceção relevante é o **Meu Pluggy / Pluggy Passport**: gratuito para as próprias contas, com acesso via API a partir do seu servidor. É hoje a opção mais promissora para o Norte, com ressalvas sobre limites e prazos.
- APIs próprias dos bancos (Inter, C6, Itaú, PicPay) são voltadas a **PJ/lojistas**. Nubank não tem API oficial para PF, e as bibliotecas não oficiais pararam de funcionar em 2023.
- "Tempo real" (segundos) só se consegue com **leitura de notificações no Android**. Open Finance entrega em horas (sincronização periódica), não segundos.
- Recomendação: fase 1 importação OFX/CSV, fase 2 endpoint de ingestão com token pessoal (alimentado por MacroDroid/Tasker), fase 3 Meu Pluggy com webhook.

---

## 1. Open Finance Brasil

### 1.1 Como funciona o compartilhamento de dados

- Não há base central de dados: a troca ocorre diretamente entre a instituição que detém os dados (transmissora) e a que os recebe (receptora). Os dados não passam pelo BCB. Fonte: [Open Finance Brasil, "O que é Open Finance?"](https://openfinancebrasil.org.br/2022/11/17/o-que-e-open-finance/) e [BCB, Open Finance](https://www.bcb.gov.br/en/financialstability/open_finance).
- A jornada começa no app/site da instituição **receptora**. O cliente é redirecionado à instituição de origem, autentica-se lá, confirma a autorização e escolhe os produtos a compartilhar. Fonte: [BNB, Open Finance](https://www.bnb.gov.br/open-finance).
- A base normativa é a [Resolução Conjunta nº 1/2020 (texto consolidado, BCB)](https://normativos.bcb.gov.br/Lists/Normativos/Attachments/51028/Res_Conj_0001_v10_P.pdf). Ela define instituição transmissora, receptora e consentimento ("manifestação livre, informada, prévia e inequívoca de vontade, feita por meio eletrônico").
- Dados de transações de conta e cartão estão no escopo. Agregadores como a Belvo expõem **até 12 meses de histórico** por instituição. Fonte: [Belvo, Available Institutions (OFDA)](https://developers.belvo.com/products/aggregation_brazil/aggregation-brazil-institutions).
- Segurança: perfis FAPI/OAuth2 com mTLS e certificados emitidos no Diretório de Participantes. Fonte comercial: [blog Mercado Pago](https://www.mercadopago.com.br/blog/open-finance-brasil-por-que-seus-dados-estao-seguros).

### 1.2 Quem pode acessar direto

- "Somente as instituições financeiras e demais instituições autorizadas a funcionar pelo Banco Central podem participar do Open Finance". Fonte: [Open Finance Brasil, Critérios de Participação](https://openfinancebrasil.org.br/criterios-de-participacao/).
- A participação é formalizada no **Diretório de Participantes**, onde a instituição autorizada registra seu papel (dados, iniciação de pagamento, crédito). Fonte: [Res. Conj. nº 1](https://normativos.bcb.gov.br/Lists/Normativos/Attachments/51028/Res_Conj_0001_v10_P.pdf).
- **ITP** (iniciador de transação de pagamento) é uma modalidade de instituição de pagamento criada para o Open Finance. Ela inicia pagamentos (Pix), mas não é, por si só, o papel de "ler extrato". Exemplos: Belvo obteve ITP em 2022 ([Finsiders](https://finsidersbrasil.com.br/economia-open/belvo-recebe-aval-para-operar-iniciacao-de-pagamento)). Pluggy foi autorizada como IP na modalidade ITP em junho/2024 e concluiu a homologação em março/2025 ([Finsiders](https://finsidersbrasil.com.br/economia-open/pluggy-obtem-autorizacao-para-operar-como-iniciador-de-pagamento/)).
- A norma prevê a "instituição integradora": receptora que repassa dados a uma entidade **parceira** não participante, sob contrato. A receptora responde pela segurança desse repasse. É esse modelo que permite a empresas sem licença consumirem dados via agregador. Fonte: [Res. Conj. nº 1](https://normativos.bcb.gov.br/Lists/Normativos/Attachments/51028/Res_Conj_0001_v10_P.pdf) e [Finsiders, modelo de parcerias](https://finsidersbrasil.com.br/conteudo-de-marca/modelo-de-parcerias-a-hora-de-padronizar-o-que-ja-funciona/).

### 1.3 Por que uma pessoa física não se conecta direto

1. É preciso ser **instituição autorizada pelo BCB** (CNPJ, capital, governança, processo de autorização).
2. É preciso registro e certificados no Diretório de Participantes, além de certificação técnica (FAPI) e homologação. Nada disso é emitido a pessoa física.
3. As APIs do banco transmissor só aceitam chamadas de participantes com certificado válido.

Conclusão: para PF, o acesso possível é **indireto**, por meio de um participante (agregador) que atua como receptor ou integrador.

### 1.4 Consentimento

- É livre, informado e específico: o titular escolhe dados, finalidade e prazo, e pode **revogar a qualquer momento** no app da receptora ou da transmissora. Fontes: [Caixa, Termos de Uso Open Finance](https://www.caixa.gov.br/open-finance/termos-de-uso/Paginas/default.aspx) e [Mercado Pago, como revogar](https://www.mercadopago.com.br/blog/revogar-compartilhamento-dados-open-finance).
- Prazo: o limite antigo era de 12 meses. A Res. Conj. nº 7/2023 abriu espaço para prazos maiores, e há notícias de consentimento por tempo indeterminado. Fontes: [Agência Gov, 10/2023](https://agenciagov.ebc.com.br/noticias/202310/bc-simplifica-renovacao-de-consentimentos-no-open-finance-e-amplia-prazo-de-validade-do-compartilhamento) e [Finsiders](https://finsidersbrasil.com.br/regulamentacao/bc-acaba-com-limite-de-12-meses-para-compartilhamento-de-dados-no-open-finance). O prazo efetivo oferecido por cada agregador fica **(verificar)**.
- **Limites operacionais** da rede (por CPF, por recurso, por mês), segundo a Belvo: transações de até 365 dias, **8 consultas/mês**; transações dos últimos 6 dias, **240 consultas/mês**; contas, 8/mês. Estourado o limite, nada mais é retornado até o mês seguinte. Fonte: [Belvo, OFDA Data Retrieval Limits](https://developers.belvo.com/products/aggregation_brazil/aggregation-brazil-data-retrieval-limits). Na prática, 240/mês dá cerca de 8 consultas por dia: Open Finance **não é tempo real**.

---

## 2. Agregadores com API para desenvolvedores

### 2.1 Pluggy

| Item | O que foi encontrado |
|---|---|
| Cobertura | Conectores Open Finance regulados para **Nubank, Inter, PicPay e Mercado Pago** (PF e PJ). Inter tem também conector direto; Mercado Pago tem conector direto PF. Fonte: [docs Pluggy, Open Finance Regulated](https://docs.pluggy.ai/docs/open-finance-regulated) |
| Webhook de transação nova | **Sim**: `transactions/created`, `transactions/updated`, `transactions/deleted`, além de `item/updated`, `item/error` etc. O payload traz `itemId`, `transactionIds` e `createdTransactionsLink`. Fonte: [docs Pluggy, Webhooks](https://docs.pluggy.ai/docs/webhooks) |
| Segurança do webhook | Header secreto customizado. Assinatura `X-Pluggy-Signature` (HMAC-SHA256 sobre o corpo bruto, rejeitar `t` com mais de 5 min). IP de origem `52.67.145.81`. Recomendação: tratar o payload como sinal e reconsultar a API. Retentativas: 3 (imediata, ~15 min, ~2 h). Fonte: [docs Pluggy, Webhooks](https://docs.pluggy.ai/docs/webhooks) |
| Frequência de sincronização | Auto-sync só em produção. Intervalos de 24, 12 ou 8 h conforme o plano (doc v2); a doc atual cita 6 a 96 h, definidos pela Pluggy. Fontes: [Updating an Item (v2)](https://v2.docs.pluggy.ai/docs/updating-an-item) e [Item](https://docs.pluggy.ai/docs/item) |
| Preço comercial | Mínimo de **R$ 2.500/mês** (produto Data) e R$ 500/mês (Payments), com excedente por requisição; trial de 15 dias. Fonte: [pluggy.ai/en/pricing](https://www.pluggy.ai/en/pricing) via resultado de busca; a página não abriu diretamente **(verificar)**. O piso de R$ 2,5 mil é confirmado por relato no [TabNews](https://tabnews.com.br/GuilhermeVieira/resolvi-o-problema-do-open-finance-caro-que-postei-aqui-achei-uma-alternativa-e-ja-esta-em-producao) |
| Requisitos | Para dados reais em conta comercial: "Unlock real data", que leva a Vendas e due diligence (empresa). Pessoa física que escolhe essa opção é direcionada ao Meu Pluggy. Fonte: [docs Pluggy, Dashboard connectors](https://docs.pluggy.ai/en/docs/guides/dashboard-connectors) |
| **Meu Pluggy / Pluggy Passport** | Gratuito para uso pessoal ("which is free"). Fonte: [docs Pluggy, Dashboard connectors](https://docs.pluggy.ai/en/docs/guides/dashboard-connectors). Fluxo de API para o próprio servidor: verificar CPF, criar time pessoal, "Create access", guardar Client ID/Secret (o secret aparece uma vez), copiar o `itemId` de cada banco e chamar `GET /accounts?itemId=…`. "Personal access doesn't list connections via `GET /v2/items`". Fonte: [GitHub pluggyai/meu-pluggy](https://github.com/pluggyai/meu-pluggy). Limite de **5 conexões** citado por resultado de busca **(verificar)**. Página: [passport.pluggy.ai](https://passport.pluggy.ai/) |
| Viabilidade pessoal | **Alta via Meu Pluggy.** O [Actual Budget](https://actualbudget.org/docs/advanced/bank-sync/pluggyai) já usa esse fluxo. Ressalvas: a doc do Actual diz que só é possível conectar ao Meu Pluggy com o trial ativo e que depois a conexão permanece mas a lista de conectores não é editável (pode ter mudado com o Passport, **verificar**). Itens expiram se o consentimento for revogado. A frequência de atualização "depende da instituição". Não está claro se webhooks e auto-sync valem para acesso pessoal **(verificar)** |

### 2.2 Belvo

| Item | O que foi encontrado |
|---|---|
| Cobertura (OFDA Brasil) | **Nubank** (retail/business), **PicPay** (retail), **Mercado Pago** (retail/business) e **Itaú** listados, com 12 meses de histórico. **Inter e C6 não aparecem** na lista consultada. Fonte: [Belvo, Available Institutions](https://developers.belvo.com/products/aggregation_brazil/aggregation-brazil-institutions) |
| Webhook de transação nova | **Sim**: `historical_update` (histórico pronto) e `new_transactions_available` (transações novas desde a última atualização). Fonte: [Belvo, Webhooks (Aggregation)](https://developers.belvo.com/developer_resources/resources-webhooks-aggregation) |
| Preço | Sandbox gratuito, "apenas para teste e avaliação". **Launch: US$ 1.000/mês**. Growth: sob consulta. "Production access to serve real customers requires a paid plan." Fonte: [Belvo, Plans and Pricing](https://belvo.com/plans-and-pricing/). Relato de ~R$ 6 mil/mês no [TabNews](https://tabnews.com.br/GuilhermeVieira/resolvi-o-problema-do-open-finance-caro-que-postei-aqui-achei-uma-alternativa-e-ja-esta-em-producao) |
| Requisitos | Contato com vendas. Houve programa de R$ 25 mil em créditos para startups ([Let's Money](https://letsmoney.com.br/fintech/belvo-creditos-startups-open-finance/)). Exigência de CNPJ não explicitada **(verificar)**, mas o modelo é B2B |
| Viabilidade pessoal | **Baixa.** Sandbox não serve para dados reais, e o plano pago não se justifica para um usuário |

### 2.3 Outros

- **TecnoSpeed (PlugBank, API Extrato Open Finance)**: voltada a software houses/ERPs. 44 bancos PF, cita Nubank, Inter e PicPay. Preço sob contato. Fonte: [TecnoSpeed](https://tecnospeed.com.br/en/plugbank/open-finance-api/). Relato de R$ 1,5 mil de entrada + R$ 540/mês no [TabNews](https://tabnews.com.br/GuilhermeVieira/resolvi-o-problema-do-open-finance-caro-que-postei-aqui-achei-uma-alternativa-e-ja-esta-em-producao). Viabilidade pessoal: baixa.
- **Klavi, Quanto, Celcoin**: atuam em Open Finance/ITP com foco B2B ([Finsiders, Klavi](https://finsidersbrasil.com.br/reportagem-exclusiva-fintechs/klavi-dobra-base-de-clientes-e-agora-mira-grandes-instituicoes-financeiras)). Não encontrei plano para desenvolvedor individual nem preço público.
- **Revendas sobre a Pluggy**: um serviço chamado "Banco MCP" cobraria a partir de R$ 19,90/mês por conta conectada, segundo relato de usuário no [TabNews](https://tabnews.com.br/GuilhermeVieira/resolvi-o-problema-do-open-finance-caro-que-postei-aqui-achei-uma-alternativa-e-ja-esta-em-producao) **(verificar; não confirmado)**. Adiciona mais um terceiro com acesso aos dados.

---

## 3. APIs próprias dos bancos

| Banco | API para PF? | O que existe |
|---|---|---|
| **PicPay** | Não encontrei | O portal [developers-business.picpay.com](https://developers-business.picpay.com/checkout/en/docs/introduction) cobre Checkout, Pix e Payment Link para **lojistas** (OAuth2 client_credentials). Serve para cobrar, não para ler o extrato pessoal |
| **Banco Inter** | Não (só PJ) | API Banking com extrato, saldo, Pix e webhooks, autenticada por **mTLS + OAuth2**. A aplicação é criada dentro da conta **PJ** ("Soluções para sua empresa > Nova Integração"). O certificado vale 1 ano. Fontes: [blog Inter, API para empresas](https://blog.inter.co/api-para-empresas/) e [Omie, integração extrato Inter](https://ajuda.omie.com.br/pt-BR/articles/11386318-configurando-a-integracao-com-o-banco-inter-extrato-via-api). Com MEI aberto, seria possível usar para a conta PJ, mas não para a conta PF |
| **Mercado Pago** | Parcial | Webhooks por aplicação ("Suas integrações"). Tópicos `payment`, `orders` etc., validados pelo header `x-signature` com o secret da aplicação. O payload traz só `data.id`; depois é preciso consultar a API. Fonte: [MP, Webhooks](https://www.mercadopago.com.br/developers/pt/docs/your-integrations/notifications/webhooks). Há `GET /v1/payments/search` (pagamentos dos últimos 12 meses) e relatórios via API (`POST /v1/account/release_report/config`). Fontes: [search payments](https://www.mercadopago.com.br/developers/en/reference/online-payments/checkout-pro/search-payments/get.md) e [relatório de liberações](https://www.mercadopago.com.br/developers/pt/docs/reports/released-money/api). Foco em **pagamentos recebidos**. Não encontrei confirmação de que Pix **enviados**, compras com cartão ou transferências saiam em webhook. Se uma conta PF pode criar aplicação e receber esses eventos fica **(verificar)** |
| **Nubank** | Não | Não há API oficial para PF. O `pynubank` (não oficial) declara "Suporte descontinuado": desde agosto/2023 o Nubank exige verificação facial, e a biblioteca não funciona mais. Alerta de bloqueio de conta por 72 h por comportamento anormal. Fonte: [GitHub andreroggeri/pynubank](https://github.com/andreroggeri/pynubank). **Risco alto** (viola termos, pode bloquear a conta, exige guardar credenciais) |
| **C6** | Não encontrei | APIs de boleto, Pix, pagamentos e cobrança voltadas a PJ/ERPs. Fonte: [C6, API](https://www.c6bank.com.br/blog/api-c6-bank). Não encontrei endpoint de extrato PF |
| **Itaú** | Não encontrei | A pesquisa não trouxe portal com extrato PF. O Itaú aparece como instituição OFDA na Belvo (acesso indireto) |

Conclusão: nenhum dos bancos citados oferece API de **leitura de extrato para pessoa física**. Para PF, o caminho oficial é Open Finance via agregador.

---

## 4. Alternativas "caseiras"

### 4.1 Importação de extrato OFX/CSV

- **Nubank (conta)**: exporta em **OFX, CSV ou PDF** pelo app (saldo > "Exportar extrato"), enviado por e-mail. Para a fatura do cartão, não confirmei exportação OFX/CSV. Fonte: [Tecnoblog](https://tecnoblog.net/responde/como-tirar-o-extrato-da-conta-nubank-no-aplicativo/).
- **Mercado Pago**: "Relatórios" > "Gerar extrato da conta" em **.pdf, .xlsx ou .csv**. Não encontrei OFX. Fonte: [blog Mercado Pago](https://www.mercadopago.com.br/blog/como-obter-extrato-mercado-pago).
- **Inter**: guia de 2020 cita "Conta Digital > Extrato > exportar OFX" ([Meu Contador Online](https://www.meucontadoronline.com.br/blog/como-exportar-o-extrato-do-banco-inter-em-formato-ofx/)). Outro guia cita só PDF no app ([Plusdin](https://plusdin.com.br/como-ver-a-movimentacao-do-banco-inter/)). **(verificar)**
- **PicPay**: há download de extrato no app ([Canaltech](https://canaltech.com.br/apps/posso-apagar-o-extrato-do-picpay/)), mas não encontrei confirmação de OFX/CSV; aparentemente só PDF **(verificar)**.

**O que exige do app:** tela de upload (Razor) e endpoint `POST /Integracao/Importacao` (multipart). Parser OFX (SGML/XML; usar `FITID` como id externo) e parser CSV por banco (layout configurável). Tela de **pré-visualização** com sugestão de categoria antes de confirmar. Deduplicação por `FITID`, ou por hash (conta+data+valor+descrição) quando não houver id.
**Prós:** zero custo, zero terceiros, cobre fatura/histórico. **Contras:** manual e periódico; PicPay pode exigir parse de PDF.

### 4.2 Leitura de notificações push no Android

- Apps Android com permissão de **acesso a notificações** leem o texto de qualquer notificação ([Android, NotificationListenerService](https://developer.android.com/reference/android/service/notification/NotificationListenerService)).
- **MacroDroid**: gatilho "Notificação recebida", filtrável por app e por texto/regex ([wiki MacroDroid, Trigger: Notification](https://macrodroidforum.com/wiki/index.php/Trigger:_Notification)), mais a ação "HTTP Request" enviando JSON com título/texto/hora a um webhook ([relato de uso](https://community.latenode.com/t/how-to-capture-android-app-notifications-and-send-them-to-google-sheets-using-make-com-automation/26485)). A versão gratuita tem limite de macros **(verificar)**.
- **Tasker + AutoNotification**: mesmo princípio ([grupo Tasker](https://groups.google.com/g/tasker/c/b0C44tkYeAE)). Há relato brasileiro de Tasker enviando notificações de banco para Google Sheets ([TabNews](https://www.tabnews.com.br/gersonagc/68fdb925-7be6-475c-b25c-6f616f8b465d)).
- Desafio real: cada banco escreve a notificação de um jeito, então o parser precisa de regras por banco e testes com notificações reais. Fonte: [TabNews, ProjeSaldo](https://www.tabnews.com.br/ProjeSaldo/pitch-projesaldo-o-app-que-mostra-hoje-quanto-vai-sobrar-no-fim-do-mes-e-como-ele-le-a-notificacao-do-banco-sem-open-finance). Nem todo banco notifica todo evento (ex.: Pix recebido) — mesma fonte.
- **iPhone**: o iOS não permite ler notificações de outros apps. O gatilho "Transação" do Atalhos cobre só Apple Pay presencial, com relatos de atraso e falhas ([Apple Developer Forums](https://developer.apple.com/forums/thread/765516)).

**O que exige do app:** endpoint de ingestão autenticado por token pessoal (seção 5.2). Parser por banco no **servidor**, não no celular: o celular manda o texto bruto e a API extrai valor, tipo e descrição com regex por pacote do app (`com.nu.production`, `com.picpay` etc. — **verificar os nomes dos pacotes**). Status "pendente de revisão" para o que não casar com nenhuma regra.
**Prós:** tempo real (segundos), gratuito, cobre qualquer banco que notifique. **Contras:** depende do celular ligado e com internet; frágil a mudanças de texto; notificação não traz id único, então dedup é heurística; o texto da notificação trafega até a VPS (usar HTTPS).

### 4.3 Leitura de e-mails de comprovante

- Alguns bancos enviam e-mail de comprovante (Pix, compra). Cobertura por banco **não confirmada (verificar caso a caso)**.
- Implementação: caixa dedicada com encaminhamento automático e um worker na VPS lendo via **IMAP** (polling), ou **Gmail API** com notificações push via Pub/Sub ([Google, Gmail push](https://developers.google.com/gmail/api/guides/push)).
- **O que exige do app:** `BackgroundService` no .NET, parser HTML por remetente, credencial OAuth/IMAP guardada cifrada. Dedup pelo `Message-ID` do e-mail.
- **Prós:** independe do celular. **Contras:** cobertura parcial, layouts mudam, dá acesso de leitura a uma caixa de e-mail (risco maior que notificação).

---

## 5. Recomendação em fases

### Fase 1 — Importação OFX/CSV (1–2 semanas de esforço)
Base para todo o resto: tabela de vínculos externos, deduplicação, pré-visualização e regras de categoria. Atende Nubank e Mercado Pago de imediato.

### Fase 2 — Endpoint de ingestão com token pessoal (1 semana + ajuste de regras)
`POST /Integracao/Transacao` para MacroDroid/Tasker (notificações) e, opcionalmente, para atalhos manuais. Resolve o exemplo "fiz um Pix de R$ 10 pelo PicPay e já aparece".

### Fase 3 — Meu Pluggy + webhook (1–2 semanas, após validar limites)
1. Criar acesso pessoal no Meu Pluggy e conectar PicPay, Nubank, Inter e Mercado Pago (limite de conexões a confirmar).
2. Guardar Client ID/Secret e `itemId`s cifrados.
3. Receber `transactions/created` em `POST /Integracao/Webhook/Pluggy`; se o acesso pessoal não tiver webhook, usar polling agendado (ex.: a cada 6 h) respeitando os limites da rede.
4. **Conciliar** com o que veio da fase 2: a notificação cria o lançamento "provisório"; o Open Finance confirma ou corrige.

### 5.1 Modelo de dados (EF Core / PostgreSQL)

Nova tabela de vínculo, sem alterar a semântica de `Transacao`:

```sql
CREATE TABLE "TransacaoExterna" (
    "Id"            serial PRIMARY KEY,
    "UsuarioId"     int NOT NULL REFERENCES "Usuario"("Id"),
    "Origem"        varchar(30)  NOT NULL,  -- 'ofx', 'csv', 'notificacao', 'pluggy', 'email'
    "IdExterno"     varchar(200) NOT NULL,  -- FITID, id Pluggy, Message-ID ou hash
    "TransacaoId"   int NULL REFERENCES "Transacao"("Id") ON DELETE SET NULL,
    "Status"        varchar(20)  NOT NULL,  -- 'pendente', 'importada', 'ignorada', 'conciliada'
    "PayloadBruto"  jsonb NULL,             -- texto/JSON original, para reprocessar regras
    "DataRecebida"  timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT "UX_TransacaoExterna_Origem_Id" UNIQUE ("UsuarioId", "Origem", "IdExterno")
);

CREATE TABLE "RegraCategoria" (            -- sugestão de categoria
    "Id" serial PRIMARY KEY, "UsuarioId" int NOT NULL,
    "Padrao" varchar(200) NOT NULL,         -- ex.: 'IFOOD' (contains/regex)
    "CategoriaId" int NOT NULL, "ContaId" int NULL, "Prioridade" int NOT NULL DEFAULT 0
);

CREATE TABLE "TokenIntegracao" (
    "Id" serial PRIMARY KEY, "UsuarioId" int NOT NULL,
    "Nome" varchar(60) NOT NULL,            -- ex.: 'MacroDroid celular'
    "HashToken" bytea NOT NULL,             -- SHA-256 do token; nunca o token puro
    "Escopo" varchar(40) NOT NULL,          -- 'ingestao'
    "UltimoUso" timestamptz NULL, "RevogadoEm" timestamptz NULL
);
```

A `UNIQUE (UsuarioId, Origem, IdExterno)` é a garantia de idempotência: um `INSERT ... ON CONFLICT DO NOTHING` torna seguro receber o mesmo evento várias vezes (retentativas de webhook, reenvio do MacroDroid, OFX importado duas vezes).

### 5.2 Endpoint de ingestão

```
POST /Integracao/Transacao
Authorization: Bearer <token pessoal>        (ou header X-Api-Key)
Idempotency-Key: <id externo ou hash>         (opcional, prevalece sobre o corpo)
Content-Type: application/json

{
  "origem": "notificacao",
  "idExterno": "picpay-2026-12-22T14:03:11-1000",   // opcional; se ausente, o servidor gera hash
  "app": "com.picpay",                                // para escolher o parser
  "textoBruto": "Você pagou R$ 10,00 para Fulano via Pix",
  "valor": null, "data": null, "descricao": null      // opcionais se textoBruto for parseado
}
```

Fluxo no `TransacaoController`/serviço novo (`IntegracaoService` em `App.Application`):
1. Validar o token: hash SHA-256 comparado em tempo constante; não revogado; atualizar `UltimoUso`.
2. Normalizar com o parser da origem/app. Sem match: gravar `TransacaoExterna` com `Status = 'pendente'` e responder `202`.
3. Calcular o id externo. Sem id do provedor, usar hash de `(origem, conta, data arredondada ao minuto, valor, descrição normalizada)`.
4. `INSERT ... ON CONFLICT DO NOTHING`. Se já existia, responder `200` com o mesmo `TransacaoId` (idempotente).
5. Aplicar `RegraCategoria` (maior prioridade que casar). Sem regra, usar a categoria "A classificar" e marcar para revisão.
6. **Conciliação**: antes de criar, procurar `Transacao` da mesma conta com o mesmo valor e `|data| ≤ 2 dias` vinda de outra origem. Se achar, vincular (`Status = 'conciliada'`) em vez de duplicar.
7. Criar a `Transacao` pelo mesmo serviço usado na digitação manual, para manter o saldo e as regras atuais. Registrar em `LogOperacoes`.

Para a Pluggy, um endpoint separado (`POST /Integracao/Webhook/Pluggy`) valida o header secreto e o `X-Pluggy-Signature`, responde `2XX` em menos de 10 s e enfileira o processamento. Um `BackgroundService` busca as transações via API pelo `createdTransactionsLink`, conforme a recomendação da Pluggy de tratar o payload como sinal ([docs](https://docs.pluggy.ai/docs/webhooks)). Tratar também `transactions/updated` e `transactions/deleted`: transação pendente que vira lançada pode mudar.

### 5.3 Segurança e LGPD

- **Tokens pessoais**: gerar com 32+ bytes aleatórios e mostrar uma única vez; guardar só o hash; permitir revogação e um token por dispositivo. Aplicar rate limiting (`Microsoft.AspNetCore.RateLimiting`) no endpoint de ingestão.
- **Webhook**: HTTPS obrigatório. Validar HMAC-SHA256 do **corpo bruto** (ler `Request.Body` antes do model binding) com `CryptographicOperations.FixedTimeEquals`. Rejeitar timestamps com mais de 5 min (replay). Header secreto adicional. Opcional: allowlist de IP (`52.67.145.81` para a Pluggy), sem depender só dela.
- **Credenciais de terceiros** (Client Secret Pluggy, IMAP/OAuth): nunca no `appsettings.json` versionado. Usar variáveis de ambiente/Docker secrets na VPS ou cifrar no banco com ASP.NET Core Data Protection (chaves persistidas fora do container). Rotacionar se vazar.
- **Minimização (LGPD art. 6º)**: guardar em `PayloadBruto` só o necessário e expurgar após N dias. Não logar texto de notificação nem tokens. O app é de uso pessoal do titular, mas dados de terceiros aparecem (nome de quem recebeu o Pix): tratar como dado pessoal.
- **Consentimento Open Finance**: documentar onde revogar (app do banco ou Meu Pluggy). Ao revogar, marcar a origem como inativa, sem apagar o histórico já importado.
- **Celular**: o app de automação tem acesso a **todas** as notificações. Filtrar por pacote no MacroDroid e enviar só as dos bancos.
- **Não usar** bibliotecas que pedem senha/certificado do banco (ex.: pynubank). Violam termos e podem bloquear a conta.

---

## 6. Tabela comparativa

| Opção | Custo estimado | Esforço (dev) | "Tempo real" | Bancos cobertos | Risco |
|---|---|---|---|---|---|
| Digitação manual (hoje) | R$ 0 | — | Imediato (manual) | Todos | Esquecimento |
| Importação OFX/CSV | R$ 0 | Baixo–médio | Dias/semanas (quando importar) | Nubank (OFX/CSV), Mercado Pago (CSV), Inter (OFX, verificar); PicPay só PDF (verificar) | Baixo |
| Notificações Android + endpoint | R$ 0 (MacroDroid grátis com limite; pago opcional, verificar) | Médio (parsers por banco) | **Segundos** | Qualquer banco que notifique; não funciona em iPhone | Médio: frágil, sem id único, depende do celular |
| E-mail de comprovante | R$ 0 | Médio | Minutos | Parcial, depende do banco (verificar) | Médio: acesso à caixa de e-mail |
| Webhook Mercado Pago | R$ 0 | Baixo | Segundos | Só Mercado Pago, e só pagamentos recebidos (envios: verificar) | Baixo |
| API Inter PJ | R$ 0 (exige conta PJ/MEI) | Médio (mTLS) | Minutos (webhook/polling) | Só Inter **PJ** | Baixo, mas não atende PF |
| **Meu Pluggy (Open Finance)** | **R$ 0** (até ~5 conexões, verificar) | Médio | Horas (sync periódico; webhook no acesso pessoal: verificar) | PicPay, Nubank, Inter, Mercado Pago, Itaú e outros | Baixo–médio: termos podem mudar, consentimento expira |
| Pluggy comercial | ≥ R$ 2.500/mês (verificar) | Médio | Horas (auto-sync 8–24 h) + webhook | Amplo | Custo inviável para uso pessoal |
| Belvo | US$ 1.000/mês (Launch) | Médio | Horas + webhook | Nubank, PicPay, MP, Itaú (Inter não listado) | Custo inviável |
| TecnoSpeed / Klavi etc. | Sob consulta (~R$ 540/mês + setup, relato) | Médio | Horas | 44 bancos PF (TecnoSpeed) | Custo; foco B2B |
| Bibliotecas não oficiais (pynubank etc.) | R$ 0 | Alto | — | Nenhum funcional hoje | **Alto**: bloqueio de conta, viola termos |

**Melhor combinação para o Norte:** OFX/CSV (histórico e reconciliação) + notificações Android (tempo real) + Meu Pluggy (fonte confiável que corrige e completa), todas desembocando no mesmo `POST /Integracao/...` com idempotência por `(Origem, IdExterno)`.

---

## Fontes principais

- Open Finance Brasil — [Critérios de Participação](https://openfinancebrasil.org.br/criterios-de-participacao/), [O que é Open Finance](https://openfinancebrasil.org.br/2022/11/17/o-que-e-open-finance/)
- BCB — [Resolução Conjunta nº 1/2020 (consolidada)](https://normativos.bcb.gov.br/Lists/Normativos/Attachments/51028/Res_Conj_0001_v10_P.pdf), [Open Finance](https://www.bcb.gov.br/en/financialstability/open_finance), [Agência Gov, consentimento](https://agenciagov.ebc.com.br/noticias/202310/bc-simplifica-renovacao-de-consentimentos-no-open-finance-e-amplia-prazo-de-validade-do-compartilhamento)
- Pluggy — [Open Finance Regulated](https://docs.pluggy.ai/docs/open-finance-regulated), [Webhooks](https://docs.pluggy.ai/docs/webhooks), [Updating an Item](https://v2.docs.pluggy.ai/docs/updating-an-item), [Dashboard connectors](https://docs.pluggy.ai/en/docs/guides/dashboard-connectors), [meu-pluggy (GitHub)](https://github.com/pluggyai/meu-pluggy), [Pluggy Passport](https://passport.pluggy.ai/), [Pricing](https://www.pluggy.ai/en/pricing)
- Actual Budget — [Pluggy.ai bank sync](https://actualbudget.org/docs/advanced/bank-sync/pluggyai)
- Belvo — [Plans and Pricing](https://belvo.com/plans-and-pricing/), [Institutions OFDA](https://developers.belvo.com/products/aggregation_brazil/aggregation-brazil-institutions), [Data Retrieval Limits](https://developers.belvo.com/products/aggregation_brazil/aggregation-brazil-data-retrieval-limits), [Webhooks](https://developers.belvo.com/developer_resources/resources-webhooks-aggregation)
- TecnoSpeed — [API Extrato Open Finance](https://tecnospeed.com.br/en/plugbank/open-finance-api/)
- Bancos — [PicPay Business Developers](https://developers-business.picpay.com/checkout/en/docs/introduction), [Inter API para empresas](https://blog.inter.co/api-para-empresas/), [Mercado Pago Webhooks](https://www.mercadopago.com.br/developers/pt/docs/your-integrations/notifications/webhooks), [pynubank](https://github.com/andreroggeri/pynubank), [C6 API](https://www.c6bank.com.br/blog/api-c6-bank)
- Caseiro — [MacroDroid Trigger: Notification](https://macrodroidforum.com/wiki/index.php/Trigger:_Notification), [Android NotificationListenerService](https://developer.android.com/reference/android/service/notification/NotificationListenerService), [Gmail push](https://developers.google.com/gmail/api/guides/push), [TabNews ProjeSaldo](https://www.tabnews.com.br/ProjeSaldo/pitch-projesaldo-o-app-que-mostra-hoje-quanto-vai-sobrar-no-fim-do-mes-e-como-ele-le-a-notificacao-do-banco-sem-open-finance), [TabNews custos Open Finance](https://tabnews.com.br/GuilhermeVieira/resolvi-o-problema-do-open-finance-caro-que-postei-aqui-achei-uma-alternativa-e-ja-esta-em-producao)
