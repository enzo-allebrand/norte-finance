# Norte — Finanças Pessoais

Aplicação web de **gestão financeira pessoal**: contas, categorias, lançamentos de receitas e despesas,
transferências entre contas e uma tela inicial com o saldo consolidado.

O Norte nasceu como trabalho da disciplina de Programação Orientada a Objetos (Quarkus + Kafka + Angular,
repositório [`poo-faculdade`](https://github.com/enzo-allebrand/poo-faculdade)). Este repositório é a
**reescrita em .NET 10 com Razor Pages**, seguindo a mesma arquitetura em camadas do *Portal do Servidor*
(API e Web separados, JWT emitido pela própria API, `RetornoApi`, log de erros com código e auditoria das
operações). O layout, as cores e o fluxo das telas são os mesmos do app Angular.

Produção: **https://financeiro.enzoallebrand.dev.br**

---

## Sumário

- [Funcionalidades](#funcionalidades)
- [Stack](#stack)
- [Arquitetura](#arquitetura)
- [Modelo de dados](#modelo-de-dados)
- [API](#api)
- [Autenticação e sessão](#autenticação-e-sessão)
- [Segurança](#segurança)
- [Erros e logs](#erros-e-logs)
- [Front-end](#front-end)
- [Como rodar localmente](#como-rodar-localmente)
- [Testes](#testes)
- [Migrations](#migrations)
- [Deploy (VPS)](#deploy-vps)
- [O que mudou em relação ao app Java/Angular](#o-que-mudou-em-relação-ao-app-javaangular)
- [Documentos](#documentos)

---

## Funcionalidades

| Tela | O que faz |
| :--- | :--- |
| **Entrar / Criar conta** (`/login`) | Login por e-mail e senha, com "Mantenha-me conectado". O cadastro é confirmado com um código enviado por e-mail; "Esqueci minha senha" usa o mesmo caminho. No primeiro acesso, uma janela cadastra as contas e as categorias escolhidas. |
| **Início** (`/`) | Saldo total, entradas e saídas (sem contar transferências), barra de proporção, saldo de cada conta, as 8 últimas movimentações e o que precisa de atenção (contas vencendo e limites perto do fim). Botão para ocultar os valores (fica salvo no navegador). |
| **Extrato** (`/transacoes`) | Lista de lançamentos com busca, filtro por tipo (entradas/saídas), conta, categoria e período, chips dos filtros ativos e resumo do que está filtrado. Novo lançamento (com "Salvar e adicionar outro" e categoria sugerida pela descrição), edição e exclusão. Vai até hoje; "Futuros" mostra as próximas parcelas. Aceita `?contaId=`, `?categoriaId=` e `?novo=1`. |
| **Agenda** (`/agenda`) | Calendário do mês com o total gasto em cada dia e os lançamentos do dia escolhido. Registra, edita e exclui gastos de qualquer dia, inclusive antigos; mostra os fixos já lançados e os **previstos**; "Não tive gastos" marca o dia sem criar lançamento. Aceita `?data=aaaa-mm-dd`. |
| **Importar** (`/importar`) | Lê o extrato do banco escolhido (PicPay em CSV, ou qualquer outro em OFX ou CSV comum), preenche a categoria pelas suas regras, pelo histórico ou pela categoria padrão, aponta os repetidos, trata pagamento de fatura como transferência e só grava depois da conferência. O arquivo não fica guardado. |
| **Painel** (`/painel`) | Gráficos: gasto acumulado comparado ao mês anterior, entradas e saídas por mês, gastos por categoria, maiores gastos e limites. **Gasto estimado** de cada mês (até 24 à frente): fixos, fatura que vence no mês e contas a pagar. Períodos de 1, 3, 6 e 12 meses. |
| **Contas a pagar** (`/contas-a-pagar`) | Boletos e contas com vencimento, avulsos ou mensais. "Pagar" cria o lançamento e, nas mensais, a conta do mês seguinte. |
| **Limites** (`/orcamento`) | Limite mensal de gastos por categoria, com aviso a partir de 80%. |
| **Lembretes** (`/lembretes`) | Lembrete diário por notificação no celular ou computador, com horário por usuário, vários aparelhos, envio de teste e instruções para instalar o app (Android e iPhone). |
| **Transferir** (`/transferencia`) | Transferência entre duas contas com prévia do saldo de cada uma antes de confirmar e aviso de saldo negativo. Descrição, categoria e data opcionais. |
| **Contas** (`/contas`) | Cartões com saldo atual, entradas/saídas da conta e total geral. Cadastro, edição (nome e saldo inicial) e exclusão. Também cadastra **cartões de crédito** (limite, fechamento e vencimento), com fatura por mês e pagamento em `/contas/fatura`, e **cofrinhos** (rendimento pelo CDI, troco automático e ajuste de saldo). |
| **Categorias** (`/categorias`) | Categorias por natureza (Receita, Despesa ou Ambos), com contagem por tipo. Cadastro, edição e exclusão. Regras de categoria automática para a importação. |
| **Lançamentos fixos** (`/fixos`) | Receitas/despesas que se repetem e entram sozinhas no extrato: todo dia N do mês, todo N-ésimo dia útil, todo último dia útil ou toda semana. Prévia das próximas 3 datas no formulário, pausar/reativar, data de término opcional. |
| **Relatório** (`/relatorio`) | Relatório do extrato com os mesmos filtros (atalhos de período, conta, categoria, tipo, busca, sem transferências): totais, barras por categoria, mês a mês, por dia (com os dias sem gastos) e lista. **PDF** com visualização, salvar e compartilhar (inclusive no app da Tela de Início do iPhone) e **exportar CSV** (Excel em português). O botão "Relatório" do extrato abre com os filtros atuais. |
| **Minha conta** (`/minha-conta`) | Troca de senha, que desconecta os outros aparelhos. |
| **Política de privacidade** (`/politica-privacidade`) | Pública. O aviso de cookies aparece na primeira visita. |

Regras de negócio principais:

- **Saldo da conta** = saldo informado + receitas − despesas, da data do saldo até hoje (transferências entram no saldo de cada conta).
  Lançamento anterior à data do saldo fica só no histórico; sem data, todos contam.
- **Totais de entradas/saídas** da tela inicial **não** contam transferências (dinheiro só mudou de conta).
- A **categoria precisa aceitar o tipo do lançamento**: "Receita" só em receitas, "Despesa" só em despesas,
  "Ambos" em qualquer um.
- **Transferência** grava dois lançamentos com o mesmo `TransferenciaId` (despesa na origem e receita no
  destino) numa única gravação. Editar ou excluir muda as duas pontas juntas.
  Sem categoria informada, usa a "Transferência" do usuário (criada automaticamente se não existir).
- **Conta ou categoria com lançamentos (ou usada num lançamento fixo) não pode ser excluída.**
- **Lançamentos fixos:** o `LancamentoFixoWorker` roda ao subir a API e a cada hora e gera as ocorrências vencidas
  até hoje (fuso de Brasília). Dia útil = segunda a sexta sem feriado nacional bancário (inclui Carnaval,
  Sexta-feira Santa, Corpus Christi e Consciência Negra; feriados estaduais/municipais não entram). Cada
  ocorrência vira um lançamento comum (editável/excluível) com a etiqueta "Fixo"; o que foi gerado e excluído não
  volta, reativar um fixo pausado não lança o período em que ficou pausado e a data de início pode ser até 12 meses
  no passado (lança os meses anteriores na hora). Índice único `(LancamentoFixoId, DataTransacao)` impede duplicidade.
- **Cartão:** a compra é gasto no dia da compra; pagar a fatura é uma transferência e não conta de novo. O cartão fica
  fora do saldo total. A fatura é calculada pelos lançamentos; compra no dia do fechamento vai para a próxima.
- **Parcelas:** até 48, uma por mês. A parcela futura só vira gasto na data dela; excluir uma exclui a compra inteira.
- **Conta a pagar:** só vira gasto ao clicar em "Pagar"; excluir o lançamento devolve a conta para pendente.
- **Agenda:** é o extrato visto por dia (sem transferências); o que se registra nela afeta o saldo e o relatório.
  Fixo previsto não é gravado nem somado. "Não tive gastos" é recusado se houver despesa digitada no dia, e uma
  despesa digitada depois prevalece sobre a marca.
- **Cofrinho:** conta que rende um percentual do CDI (taxa diária do Banco Central, valor bruto, sem IR nem IOF) e pode
  guardar o troco das despesas registradas no app: R$ 29,90 com 5x guarda R$ 0,50. Extrato importado, lançamento fixo e
  compra no cartão não geram troco.
- **Contas a pagar no lembrete:** 5, 3 e 1 dia antes, no vencimento e depois dele, até pagar.
- **Lembrete:** sai todos os dias no horário escolhido (Brasília, padrão 20:00), no máximo um por dia. A opção "Lembrar
  mesmo com lançamentos registrados", desmarcada, dispensa o dia já registrado ou marcado como "Não tive gastos".
- Valores com no máximo 2 casas decimais e até R$ 9.999.999.999,99.
- Cada usuário só vê e altera os próprios dados: toda consulta filtra pelo usuário do token (o id nunca vem
  do corpo da requisição).

---

## Stack

| Camada | Tecnologia |
| :--- | :--- |
| Back-end | C# / **.NET 10**, ASP.NET Core Web API |
| Front-end | **Razor Pages** + jQuery 3.7 + CSS próprio (sem framework de UI), fonte Inter |
| Banco | **PostgreSQL** com **EF Core 10** (Npgsql) e migrations aplicadas no boot da API |
| Autenticação | **JWT HMAC-SHA256** emitido pela API, enviado no header `Authorization` |
| Testes | **xUnit v3** + **NSubstitute** |
| Infra | Docker (imagens Alpine), GitHub Actions → GHCR → VPS, Caddy como proxy reverso |

---

## Arquitetura

Mesma divisão de projetos do Portal do Servidor:

```
NorteFinance.sln
├── App.Api            Web API: controllers finas, JWT (emissão/validação), filtros de erro e de renovação
│                      de token, rate limit, CORS, health check, LancamentoFixoWorker e CofrinhoWorker
│                      (rotinas horárias) e LembreteWorker (lembretes, a cada 30 s).
│                      Program.cs roda as migrations no boot.
├── App.Application    Services com as regras de negócio (um por domínio) + LogService/LogErroService.
│                      Registro em DependencyInjectionConfig.cs.
├── App.Domain         Entities, DTOs, Enums, Exceptions e Interfaces (services e repositórios). Sem infra.
├── App.Persistence    AppDbContext, RepositoryBase<T>, UnitOfWork, Migrations.
├── App.Infrastructure Serviços externos: envio de Web Push (notificações).
├── App.Common         Utilitários: Criptografia (PBKDF2), JsonLog (serialização mascarada), Texto, Valores,
│                      CalendarioDiasUteis (feriados nacionais + Páscoa).
├── App.Web            Razor Pages (uma por tela) + wwwroot/js (core, services e pages) + css/site.css.
└── App.Tests          Testes de services, segurança (JWT, autorização das controllers) e utilitários.
```

**Fluxo de uma requisição**

```
Browser ── App.Web (Razor Page estática + JS) ──fetch──▶ App.Api
                                                         │ Controller: lê AuthData do token e o IP,
                                                         │ chama o service, devolve RetornoApi
                                                         ▼
                                                  App.Application (Service: valida, grava, loga)
                                                         ▼
                                                  App.Persistence (EF Core) ──▶ PostgreSQL
```

**Convenções (as mesmas do Portal)**

- Controller sem regra de negócio: só `ObterAuth()`, `ObterIp()`, chamada ao service e `RetornoApi`.
- Naming de ponta a ponta: tela `transacoes` → `js/pages/transacoes.js` → `js/services/transacaoService.js`
  → `TransacaoController` → `ITransacaoService`/`TransacaoService` → `TransacaoDTO`.
- DI por construtor com campos `private readonly` (sem *primary constructor*).
- Mensagem para o usuário = `RegraNegocioException`; qualquer outra exceção é erro real (vai para o log).
- Toda operação que grava registra auditoria com `ILogService.InsereLog(auth, descricao, ip, ...)`.
- Todo texto vindo da API passa por `escaparHTML` antes de ir para o HTML.

---

## Modelo de dados

| Tabela | Colunas principais |
| :--- | :--- |
| `Usuario` | `Id`, `Nome` (120), `Email` (180, único, minúsculo), `SenhaHash`, `EmailConfirmado`, `VersaoSessao`, `DataCriacao` |
| `CodigoVerificacao` | `UsuarioId`, `Finalidade` (confirmar e-mail ou recuperar senha), `CodigoHash`, `EnviadoEm`, `ExpiraEm`, `Tentativas`, `InicioJanela`, `EnviosNaJanela` |
| `Conta` | `Id`, `Descricao` (150), `SaldoInicial` numeric(12,2), `Tipo` (1 conta, 2 cartão, 3 cofrinho), `Limite`, `DiaFechamento`, `DiaVencimento`, `PercentualCdi`, `RendimentoAte`, `RendimentoPendente`, `TrocoContaId`, `TrocoMultiplicador`, `UsuarioId`, `DataCriacao` |
| `Categoria` | `Id`, `Descricao` (150), `Tipo` (`R`/`D`/`A`), `UsuarioId` |
| `Transacao` | `Id`, `Descricao` (500), `Valor` numeric(12,2), `Tipo` (`R`/`D`), `DataTransacao` (timestamp sem fuso), `TransferenciaId` (uuid), `LancamentoFixoId` (FK `SET NULL`), `ParcelamentoId`, `Parcela`, `TotalParcelas`, `IdentificadorBanco`, `ContaId`, `CategoriaId`, `UsuarioId`, `DataCriacao` |
| `RegraCategoria` | `Id`, `Texto` (vazio = categoria padrão), `CategoriaId`, `UsuarioId` |
| `TaxaCdi` | Taxa diária do CDI publicada pelo Banco Central |
| `LancamentoFixo` | `Id`, `Descricao`, `Valor`, `Tipo`, `ContaId`, `CategoriaId`, `Regra` (1 dia do mês, 2 n-ésimo dia útil, 3 último dia útil, 4 semanal), `Dia`, `DataInicio`, `DataFim`, `UltimaOcorrencia` (gerado até), `Ativo`, `UsuarioId` |
| `ContaPagar` | `Id`, `Descricao`, `Valor`, `Vencimento`, `Mensal`, `DiaVencimento`, `ProximaGerada`, `CategoriaId`, `TransacaoId` (preenchido = paga), `UsuarioId` |
| `Orcamento` | `Id`, `CategoriaId`, `Valor`, `UsuarioId` |
| `DiaSemGasto` | `Id`, `UsuarioId`, `Data` (único por usuário), `DataCriacao` — marca "Não tive gastos" |
| `LembreteConfiguracao` | `Id`, `UsuarioId` (único), `Ativo`, `Horario`, `LembrarSempre`, `UltimoEnvio` |
| `InscricaoPush` | `Id`, `UsuarioId`, `Endpoint` (único), `P256dh`, `Auth`, `DataCriacao` — aparelho que recebe notificações |
| `LogErro` | Erros reais com código (`Codigo` único), rota, parâmetros mascarados e stack trace |
| `LogOperacoes` | Auditoria: usuário, descrição, IP, `Antes`/`Depois` (JSON mascarado) |

Chaves estrangeiras de `Transacao` para `Conta`/`Categoria`/`Usuario` são `RESTRICT`: o banco também impede
excluir conta ou categoria com lançamentos. Índices em `(UsuarioId, DataTransacao)`, `ContaId`, `CategoriaId`
e `TransferenciaId`.

---

## API

Todas as respostas usam o envelope `RetornoApi`:

```json
{ "status": "success | aviso | error | acesso_negado", "data": {}, "message": "...", "token": "...", "codigoErro": "FFC8ST9C" }
```

| Método | Rota | Acesso | Descrição |
| :--- | :--- | :--- | :--- |
| POST | `/Login/Logar` | anônimo (15/min por IP) | `{ email, senha, manterConectado }` → usuário + token |
| POST | `/Usuario/Cadastrar` | anônimo (5/min por IP) | `{ nome, email, senha }` → envia o código por e-mail (não abre sessão) |
| POST | `/Usuario/ConfirmarEmail` | anônimo (15/min por IP) | `{ email, codigo, senha, manterConectado }` → usuário + token |
| POST | `/Usuario/SolicitarRecuperacao` | anônimo (5/min por IP) | `{ email }` — mesma resposta com ou sem cadastro |
| POST | `/Usuario/RedefinirSenha` | anônimo (15/min por IP) | `{ email, codigo, novaSenha }` |
| POST | `/Usuario/AlterarSenha` | logado | `{ senhaAtual, novaSenha }` — derruba as outras sessões |
| POST | `/Usuario/ConcluirPrimeiroAcesso` | logado | `{ contas, categorias }` |
| GET | `/Usuario/Autenticado` | logado | Usuário da sessão |
| GET | `/Dashboard/Resumo` | logado | Saldo geral, totais, contas e últimas movimentações |
| GET | `/Conta/Listar` | logado | Contas com saldo apurado |
| POST | `/Conta/Incluir` | logado | `{ descricao, saldoInicial }` ou `{ descricao, cartao: true, limite?, diaFechamento, diaVencimento }` ou `{ descricao, saldoInicial, cofrinho: true, percentualCdi?, trocoContaId?, trocoMultiplicador? }` |
| POST | `/Conta/AjustarCofrinho/{id}` | logado | `{ saldo }`: lança a diferença |
| PUT | `/Conta/Alterar/{id}` | logado | `{ descricao, saldoInicial? }` |
| DELETE | `/Conta/Excluir/{id}` | logado | Bloqueado se houver lançamentos |
| GET | `/Categoria/Listar` | logado | |
| POST | `/Categoria/Incluir` | logado | `{ descricao, tipo: "R" \| "D" \| "A" }` |
| PUT | `/Categoria/Alterar/{id}` | logado | |
| DELETE | `/Categoria/Excluir/{id}` | logado | Bloqueado se houver lançamentos |
| GET | `/RegraCategoria/Listar` | logado | Regras e categorias padrão |
| POST / PUT / DELETE | `/RegraCategoria/Incluir`, `/Alterar/{id}`, `/Excluir/{id}` | logado | `{ texto, categoriaId }` |
| PUT | `/RegraCategoria/SalvarPadrao` | logado | `{ padraoDespesaId?, padraoReceitaId? }` |
| GET | `/Transacao/Listar` | logado | Query: `contaId`, `categoriaId`, `tipo`, `dataInicio`, `dataFim` (`aaaa-mm-dd`), `busca`, `semTransferencias`, `semFuturos`, `pagina`, `tamanho` → itens e totais do filtro |
| GET | `/Transacao/Sugestoes` | logado | Categoria e conta usadas em cada descrição recente |
| POST | `/Transacao/Incluir` | logado | `{ descricao, valor, tipo, dataTransacao?, contaId, categoriaId, parcelas? }` |
| PUT | `/Transacao/Alterar/{id}` | logado | Transferência usa `AlterarTransferencia` |
| DELETE | `/Transacao/Excluir/{id}?excluirPar=true` | logado | Em transferência, remove as duas pontas. Devolve `desfazerId` |
| POST | `/Transacao/DesfazerExclusao/{desfazerId}` | logado | Desfaz a última exclusão do usuário (10 minutos) |
| POST | `/Transacao/Transferir` | logado | `{ contaOrigemId, contaDestinoId, valor, descricao?, categoriaId?, dataTransacao? }` |
| GET | `/Transacao/Transferencia/{transferenciaId}` | logado | As duas pontas juntas, para editar |
| PUT | `/Transacao/AlterarTransferencia/{transferenciaId}` | logado | Mesmo corpo de `Transferir`; sem data, mantém a atual |
| GET | `/LancamentoFixo/Listar` | logado | Fixos com a regra descrita e a próxima data |
| POST | `/LancamentoFixo/Incluir` | logado | `{ descricao, valor, tipo, contaId, categoriaId, regra, dia, dataInicio?, dataFim? }` — já lança as ocorrências vencidas |
| PUT | `/LancamentoFixo/Alterar/{id}` | logado | Vale para as próximas ocorrências |
| POST | `/LancamentoFixo/AlterarStatus/{id}?ativo=` | logado | Pausar/reativar |
| DELETE | `/LancamentoFixo/Excluir/{id}` | logado | Mantém os lançamentos já gerados |
| GET | `/LancamentoFixo/Simular?regra=&dia=&dataInicio=` | logado | Próximas 3 datas da regra (não grava) |
| GET | `/Fatura/Obter/{contaId}?mes=aaaa-mm` | logado | Sem `mes`: a mais antiga em atraso ou a aberta |
| POST | `/Fatura/Pagar` | logado | `{ contaId, contaOrigemId, valor, data? }` |
| GET | `/ContaPagar/Listar` | logado | Pendentes e pagas recentes |
| POST / PUT / DELETE | `/ContaPagar/Incluir`, `/Alterar/{id}`, `/Excluir/{id}` | logado | `{ descricao, valor, vencimento, categoriaId, mensal }` |
| POST | `/ContaPagar/Pagar/{id}` | logado | `{ contaId, valor, data }` |
| GET / POST / DELETE | `/Orcamento/Listar`, `/Salvar`, `/Excluir/{id}` | logado | `{ categoriaId, valor }` |
| GET | `/Painel/Obter?meses=` | logado | Dados dos gráficos (1 a 24 meses) |
| GET | `/Painel/Estimativa?mes=aaaa-mm` | logado | Gasto estimado do mês, por origem e com os itens |
| GET | `/Importacao/Bancos` | logado | Layouts de extrato aceitos |
| POST | `/Importacao/Analisar` | logado | `{ contaId, banco, conteudo }` — não grava |
| POST | `/Importacao/Confirmar` | logado | `{ contaId, itens }` |
| GET | `/Relatorio/Extrato` | logado | Filtros do extrato + `semTransferencias`; totais, por categoria, por mês, por dia e lançamentos |
| GET | `/Agenda/Mes?ano=&mes=` | logado | Todos os dias do mês com lançamentos, previstos e totais |
| POST | `/Agenda/MarcarSemGastos` | logado | `{ data }` — até hoje e sem despesa digitada no dia |
| DELETE | `/Agenda/DesmarcarSemGastos/{data}` | logado | |
| GET | `/Lembrete/Obter` | logado | Configuração, chave pública VAPID e aparelhos do usuário |
| PUT | `/Lembrete/Salvar` | logado | `{ ativo, horario: "HH:mm", lembrarSempre }` |
| POST | `/Lembrete/InscreverAparelho` | logado | `{ endpoint, p256dh, auth }` (PushSubscription do navegador) |
| POST | `/Lembrete/RemoverAparelho` | logado | `{ endpoint }` |
| POST | `/Lembrete/EnviarTeste` | logado | Notificação de teste para os aparelhos do usuário |
| GET | `/health` | anônimo | Confere a conexão com o banco |

Em desenvolvimento o documento OpenAPI fica em `/openapi/v1.json`.

---

## Autenticação e sessão

- A API valida e-mail/senha (`LoginService`) e emite um **JWT** (`JwtIssuerOptions.Token`). O token só leva
  `sub = "{IdUsuario}.{Perfil}"` e o claim `Permissao` — nenhum dado pessoal.
- O front guarda o token no cookie `NF-Token` (como o `CP-Token` do Portal) e envia em
  `Authorization: Bearer …`. A API não lê cookies, o que elimina CSRF.
- **Sessão deslizante:** o `RenovarTokenFilter` devolve um token novo em toda resposta autenticada (5 h a
  partir da última requisição, `Jwt:ExpirationMinutes`). O cookie é de sessão do navegador.
- **Mantenha-me conectado:** o token ganha o claim `sessao_expira` com um teto fixo (`Jwt:ManterConectadoHoras`,
  padrão 7 dias); as renovações nunca passam dele e o cookie fica persistente até essa data.
- A cada requisição o middleware confere se o usuário do token ainda existe no banco.
- **Código por e-mail** (cadastro e recuperação): 6 dígitos, 15 minutos, 5 tentativas, 10 envios por 24 h; na recuperação, também 5 pedidos e 10 tentativas por rede e e-mail em 24 h. Configuração
  `Email` (`Usuario`, `Senha`; padrão Gmail com senha de app). Sem ela, em Development o código aparece no console da
  API; em produção o cadastro é recusado com aviso.
- **Trocar a senha derruba as outras sessões** (claim `versao_sessao` conferido com o banco).
- Sair = apagar o cookie (o token não é guardado no servidor).

---

## Segurança

- Senhas com **PBKDF2-SHA256** (210 mil iterações, salt aleatório). Hash antigo com menos iterações é regravado
  no próximo login.
- Login com a mesma mensagem e o mesmo custo para e-mail inexistente e senha errada (não revela cadastros).
- JWT validado de verdade (assinatura, algoritmo fixo HS256, issuer, audience e validade, `ClockSkew` zero).
  A API **não sobe** fora de Development com chave curta (< 32 bytes) ou de exemplo.
- Isolamento por usuário em todos os services (testado: conta/categoria/lançamento de outra pessoa = "não
  encontrado").
- Rate limit: 300 req/min por IP no geral, 15/min no login e 5/min no cadastro. Atrás do Caddy, o IP real vem
  de `X-Forwarded-For`, aceito só de proxies em redes privadas (`ForwardedHeaders:ProxiesConfiaveis`).
- Front com **Content-Security-Policy** sem script inline (`script-src 'self'`), `frame-ancestors 'none'`,
  `nosniff`, HSTS em produção; API sem header `Server` e com `Cache-Control: no-store`.
- Web Push: a API só envia para os serviços de push conhecidos (Google, Mozilla, Apple e Microsoft), sem seguir
  redirecionamento; a notificação não mostra valores e sair da conta desativa o aparelho.
- Nenhum segredo no repositório: connection string, `Jwt__Secret`, `Email__Senha` e `WebPush__PrivateKey` só em variáveis de ambiente / `.env` da VPS.

---

## Erros e logs

- `RegraNegocioException` → HTTP 400, `status: "aviso"`, mensagem original (alerta amarelo na tela).
- Sessão inválida → 401 (o front volta para o login). Sem permissão → 403 `acesso_negado`.
- Índice único violado em corrida (ex.: dois cadastros com o mesmo e-mail) → 409 com mensagem amigável.
- Registro alterado/excluído por outra operação no meio da requisição (versão `xmin` de lançamento fixo, conta a pagar, usuário etc., linha já
  removida, FK para algo excluído agora há pouco) → 409 pedindo para atualizar a página.
- **Qualquer outro erro** → 500 com mensagem genérica e um **código** (ex.: `FFC8ST9C`) gravado no `LogErro`
  com rota, parâmetros (senha/token mascarados) e stack trace. O front mostra "(Código: …)".
- `LogOperacoes` registra login (inclusive recusado), cadastro e toda inclusão/alteração/exclusão, com o
  antes/depois em JSON. Os logs gravam em scope próprio e nunca derrubam a operação.
- A aplicação não apaga logs; expurgo manual direto no banco, se o volume crescer.

---

## Front-end

- `Pages/Shared/_Layout.cshtml`: topbar com navegação (desktop) e barra inferior (celular), igual ao app Angular.
  `_LayoutLogin.cshtml` para a tela de acesso.
- `wwwroot/css/site.css`: o CSS do Angular (`styles.css` + `app.css`) com os tokens de cor do tema claro e
  escuro (azul `#1e40af` / `#3b82f6`, Inter), mais complementos do Razor (foco por teclado, `hidden`).
- `wwwroot/js/core`: `config.js` (URL da API vinda do `appsettings`), `tema-inicial.js` (tema antes de pintar,
  chave `norte_theme`), `guarda-sessao.js` (sem cookie → `/login`), `cookies.js`, `requester.js` (chamadas,
  token, 401/403), `functions.js` (formatação, datas, alertas, modal, listas, tema), `datas.js` (campos de data em dd/mm/aaaa em qualquer idioma de navegador), `valores.js` (campo de valor com máscara de centavos), `formularios.js` (selects, gravar no modal,
  excluir com confirmação), `lancamentos.js`, `graficos.js` (SVG próprio), `consentimento.js` (cookies), `primeiro-acesso.js`,
  `notificacoes.js` e `layout.js`.
- `wwwroot/js/services`: uma função por endpoint (`Conta_Listar`, `Transacao_Transferir`...).
- Responsivo: topbar no desktop; no celular, barra inferior com Início, Agenda, Extrato, Contas e **Mais**
  (Painel, Contas a pagar, Transferir, Categorias, Limites, Fixos, Importar, Relatório, Lembretes, Minha conta, Sair). Formulários abrem como "sheet" de baixo para cima, resumos viram
  linhas em telas estreitas e a lista do relatório vira cartões.
- `wwwroot/js/pages`: lógica de cada tela.

### App instalável e notificações

- `manifest.webmanifest` + ícones tornam o site instalável; `sw.js` cuida só das notificações (sem cache offline).
- Android: Chrome, Firefox, Edge e Samsung Internet recebem notificações com ou sem instalar.
- iPhone/iPad: exige iOS 16.4 ou mais novo e o app aberto pelo ícone da Tela de Início (limite da Apple, vale para
  qualquer navegador).
- Exige as chaves VAPID (`WebPush:PublicKey`, `WebPush:PrivateKey`, `WebPush:Subject`), geradas uma única vez com
  `npx web-push generate-vapid-keys`. Sem elas só o lembrete fica desativado. Trocar as chaves desativa todos os
  aparelhos.

---

## Como rodar localmente

Pré-requisitos: **.NET SDK 10** e **Docker** (para o PostgreSQL).

```bash
# 1. PostgreSQL local (porta 5432, banco norte_finance, usuário/senha postgres)
docker compose up -d

# 2. Ferramenta do EF (versão fixada em dotnet-tools.json)
dotnet tool restore

# 3. Configuração local da API (arquivo ignorado pelo git)
cp App.Api/appsettings.Development.example.json App.Api/appsettings.Development.json
#    -> ajuste a senha do banco (postgres) e, se quiser, a chave Jwt:Secret

# 4. API (http://localhost:5290 / https://localhost:7290) — aplica as migrations ao subir
dotnet run --project App.Api --launch-profile https

# 5. Web (https://localhost:7280) — em outro terminal
dotnet run --project App.Web --launch-profile https
```

O `launchSettings.json` do Web já aponta `ApiBaseUrl` para a API local. Em produção o Web usa `/api`
(mesmo domínio, roteado pelo Caddy).

---

## Testes

```bash
dotnet test App.Tests/App.Tests.csproj
```

Cobrem as regras dos services (saldos, compatibilidade de categoria, transferência atômica com as duas pontas,
exclusões bloqueadas, filtros do extrato, isolamento entre usuários, cadastro e login, geração dos lançamentos
fixos sem duplicar, agenda, lembretes, envio de push, relatório, códigos por e-mail, cartão e parcelas, contas a pagar, limites, importação), o calendário de dias úteis (Páscoa, Carnaval, Corpus Christi, último/5º dia útil), o JWT (round-trip,
chave errada, `alg: none`, expiração, teto do "mantenha-me conectado"), a exigência de `[Authorize]` em todas
as actions exceto as de acesso (login, cadastro, códigos) e os utilitários (hash de senha, máscara de log, e-mail).

O CI (`.github/workflows/deploy.yml`) roda build, testes e
`dotnet ef migrations has-pending-model-changes` em todo push e pull request.

---

## Migrations

```bash
# Nova migration depois de alterar entidade ou AppDbContext
dotnet tool run dotnet-ef migrations add NomeDaMudanca --project App.Persistence --startup-project App.Api

# Conferir se ficou alguma mudança de modelo sem migration (não conecta no banco)
dotnet tool run dotnet-ef migrations has-pending-model-changes --project App.Persistence --startup-project App.Api
```

A API aplica as migrations pendentes ao subir (`Database.Migrate()` no `Program.cs`). Modelo alterado sem
migration impede a subida — o CI barra antes.

---

## Deploy (VPS)

Push na `main` → GitHub Actions testa, publica `ghcr.io/enzo-allebrand/norte-finance-api` e
`ghcr.io/enzo-allebrand/norte-finance-web` (`latest` + SHA) e, com os secrets `VPS_HOST`, `VPS_USER`,
`VPS_SSH_KEY` (e opcionalmente `VPS_KNOWN_HOSTS`) configurados, roda `docker compose pull && up -d` em
`/opt/stack/apps/norte-finance`. Sem os secrets o deploy é pulado (build e testes continuam).

### Primeira subida (substituindo o app Java em financeiro.enzoallebrand.dev.br)

1. **Banco novo** no PostgreSQL da VPS (o schema é criado pelas migrations):
   ```bash
   docker exec -it postgres psql -U postgres -c "CREATE USER norte_finance WITH PASSWORD '<senha-forte>';"
   docker exec -it postgres psql -U postgres -c "CREATE DATABASE norte_finance OWNER norte_finance;"
   ```
2. **Stack**: crie `/opt/stack/apps/norte-finance/` com o `docker-compose.yml` de
   [`deploy/docker-compose.prod.yml`](deploy/docker-compose.prod.yml) e o `.env` a partir de
   [`deploy/.env.example`](deploy/.env.example) (`chmod 600 .env`; `Jwt__Secret` com `openssl rand -base64 48`).
3. **Imagens**: rode o workflow (push na `main` ou *Run workflow*) e, na VPS, `docker compose pull && docker compose up -d`.
   Acompanhe `docker compose logs -f api` — as migrations rodam antes de aceitar requisições.
4. **Caddy**: no bloco `financeiro.enzoallebrand.dev.br`, troque os upstreams `financeiro-api:8080` /
   `financeiro-web:80` por `norte-finance-api:8080` / `norte-finance-web:8080` (modelo em
   [`deploy/Caddyfile.example`](deploy/Caddyfile.example)) e recarregue o Caddy.
5. **E-mail**: preencha `Email__Usuario` e `Email__Senha` no `.env` (sem isso ninguém consegue se cadastrar).
   **Notificações** (opcional): gere as chaves VAPID e preencha `WebPush__*` no `.env`.
6. **Conferir**: `curl https://financeiro.enzoallebrand.dev.br/api/health` → `Healthy`; criar uma conta, um
   lançamento e uma transferência pela tela.
7. **Desligar o app Java** quando estiver tudo certo: `docker compose down` em `/opt/stack/apps/financeiro`
   (libera também o Kafka e o volume `kafka_financeiro_data`, que pode ser removido depois).

> O banco é novo: os usuários do app Java precisam criar a conta de novo (o schema e o hash de senha mudaram).

### Rollback

Volte o Caddy para os upstreams `financeiro-api`/`financeiro-web` e suba de novo a stack Java em
`/opt/stack/apps/financeiro`. Para uma versão anterior do Norte, use a tag `:<sha>` das imagens no compose.

### Backup

```bash
docker exec postgres pg_dump -U postgres -Fc norte_finance > backup_norte_finance_$(date +%F).dump
```

---

## O que mudou em relação ao app Java/Angular

| Antes (poo-faculdade) | Agora (norte-finance) |
| :--- | :--- |
| Quarkus (Java 17) multi-módulo | .NET 10, projetos `App.*` no padrão do Portal do Servidor |
| Angular 22 (SPA) | Razor Pages + jQuery (uma página por tela), mesmo layout e cores |
| Kafka: lançamento/transferência enfileirados (202 + polling de status) | Gravação síncrona em transação; a resposta já traz o lançamento salvo |
| JWT RS256 em cookie HttpOnly | JWT HS256 no cookie `NF-Token` + header `Authorization`, sessão deslizante e "mantenha-me conectado" |
| BCrypt | PBKDF2-SHA256 |
| Hibernate `schema update` | EF Core Migrations aplicadas no boot |
| Erros com mensagem crua | `RetornoApi` + `LogErro` com código + auditoria em `LogOperacoes` |
| Tabelas `snake_case` (`transacao`, `evento_processado`) | Tabelas PascalCase (`Transacao`, `LogErro`, `LogOperacoes`); sem `evento_processado` |

---

## Documentos

- [`docs/PROXIMOS-PASSOS.md`](docs/PROXIMOS-PASSOS.md) — roteiro do próximo deploy (preparo da VPS, chaves dos
  lembretes, conferência e rollback), para uma pessoa ou um assistente de IA.
- [`.agents/skills/finance/SKILL.md`](.agents/skills/finance/SKILL.md) — skill para assistentes de IA: mapa por
  área (acesso, lançamentos, cartão e planejamento, agenda e lembretes, cadastros, relatório e painel), arquitetura, segurança e checklist de
  funcionalidade nova.

---

Desenvolvido por **Enzo Allebrand**.
