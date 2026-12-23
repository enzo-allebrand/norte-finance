---
name: finance
description: Manutenção e evolução do Norte Finance (app de finanças pessoais em .NET 10 + Razor Pages + jQuery, PostgreSQL/EF Core, em produção em financeiro.enzoallebrand.dev.br). Use sempre que for criar ou alterar funcionalidade, corrigir bug, revisar código, mexer em migrations, telas, deploy ou commits deste repositório.
---

# Norte Finance

App de finanças pessoais (contas, categorias, lançamentos, transferências, lançamentos fixos/recorrentes,
relatório do extrato). Reescrita em .NET do antigo app Java/Quarkus + Kafka + Angular (`poo-faculdade`), com a
**mesma arquitetura do Portal do Servidor** e o **mesmo visual do app Angular**. Está em produção em
`https://financeiro.enzoallebrand.dev.br` desde 23/12/2026 (substituiu o app Java).

Leia também, quando precisar de detalhe: `README.md` (arquitetura, API, segurança, deploy),
`docs/PROXIMOS-PASSOS.md` (VPS, segredos, backlog) e `docs/estudo-integracao-bancaria.md`.

## Regras que não se negociam

1. **Commits**: autor `Enzo Allebrand <enzoedu445@gmail.com>`, **sem** linha `Co-Authored-By` nem qualquer
   menção a IA. Use `git -c user.name="Enzo Allebrand" -c user.email="enzoedu445@gmail.com" commit ...`.
   Nunca use outro e-mail. Commit e push só quando o Enzo pedir.
2. **Segredos fora do repositório** (repo público): nada de senha, connection string real ou `Jwt:Secret` em
   arquivo versionado. Local: `App.Api/appsettings.Development.json` (ignorado pelo git). Produção: `.env` na VPS.
3. **Produção**: nada destrutivo (DROP, `docker volume rm`, apagar pasta, `migrations remove` de migration já
   aplicada) sem backup (`pg_dump`) e confirmação explícita do Enzo.
4. **Manter a arquitetura e o clean code**: siga os padrões abaixo; não introduza MediatR, AutoMapper,
   repositório específico por entidade, async "só porque sim" ou framework de front.
5. Em dúvida sobre regra de negócio, **pergunte** antes de implementar.

## Arquitetura (camadas)

```
App.Api          Controllers finas, Startup (DI, JWT, rate limit, CORS), Erros/, Auth/, Workers/
App.Application  Services (regra de negócio + log de auditoria) — DependencyInjectionConfig registra tudo
App.Domain       Entities, DTOs, Enums, Exceptions, Interfaces (Application e Repositories)
App.Persistence  AppDbContext, RepositoryBase<T>, UnitOfWork, Migrations
App.Common       Utilitários sem dependência (Criptografia, JsonLog, Texto, Valores, CalendarioDiasUteis)
App.Web          Razor Pages "casca" + jQuery: o conteúdo vem da API via JS (wwwroot/js)
App.Tests        xUnit v3 + NSubstitute, RepositorioFake<T> em memória, fixture Cenario
```

Dependências: Api → Application → Domain ← Persistence; Common é usado por todos. Application **não** referencia
EF Core (só `IQueryable`/`IRepositoryBase<T>`).

### Fluxo de uma requisição

1. Controller herda `NorteFinanceControllerBase`, tem `[Authorize(Policy = nameof(TipoUsuario.Usuario))]`
   (o teste `ControllersSegurancaTests` falha se faltar) e só faz
   `Ok(RetornoApi.Sucesso(_service.X(request, ObterAuth(), ObterIp()), "Mensagem."))`. Sem try/catch.
2. Service recebe `AuthData auth` (+ `string? ip` quando grava) e **sempre filtra por `auth.IdUsuario`**
   (id de outro usuário = "não encontrado", nunca 403 — evita IDOR).
3. Mensagem para o usuário = `throw new RegraNegocioException("...")` → 400 `aviso`.
   `NaoAutenticadoException` → 401, `AcessoNegadoException` → 403.
4. Exceção não tratada: `LogErroActionFilter` → `ErroApi`: 500 genérico + código do `LogErro`.
   Índice único → 409 (mensagem de `[MensagemConflito("...")]` na action);
   `DbUpdateConcurrencyException`/FK violada (corrida) → 409 "atualize a página".
5. Toda gravação registra auditoria com `_logService.InsereLog(auth, "Descrição.", ip, antes:, depois:)`
   **depois** que a operação deu certo (usa scope próprio; nunca derruba a operação).
6. Resposta é sempre o envelope `RetornoApi { status, data, message, token, codigoErro }`. O `RenovarTokenFilter`
   coloca token renovado em toda resposta autenticada (sessão deslizante).

### Persistência — pegadinhas

- `IRepositoryBase<T>.Query(where)` é **AsNoTracking**. Para alterar: leia com `Query`, altere e chame
  `Update(entidade)`. Não carregue navegações (`Include`) em entidade que vai ser alterada (Update anexa o grafo).
- Cada `Insert/Update/Remove` já faz `SaveChanges`. Várias gravações que precisam ser atômicas:
  `_unitOfWork.ExecuteInTransaction(() => { ... })` (aninhar é seguro; no rollback o ChangeTracker é limpo).
- `LancamentoFixo.Versao` é o `xmin` do PostgreSQL (concorrência otimista entre a rotina e o usuário). Se outra
  entidade precisar do mesmo controle: `public uint Versao { get; set; }` + `.IsRowVersion()` no AppDbContext
  (o Npgsql não gera DDL para xmin).
- Datas: `DateTime` sem fuso (`timestamp without time zone`, horário de Brasília; container com
  `TZ=America/Sao_Paulo`, switch `Npgsql.EnableLegacyTimestampBehavior`). Datas sem hora: `DateOnly`.
- Valores: `decimal` com `HasPrecision(12, 2)`; valide com `TransacaoService.ValidarValor` / `Valores`.
- Enums gravados como código de uma letra (`R`, `D`, `A`) via converter; `RegraRecorrencia` como int.
- Mudou entidade ou `AppDbContext`? Gere migration (o CI barra modelo sem migration):
  `dotnet tool run dotnet-ef migrations add NomeDaMudanca --project App.Persistence --startup-project App.Api`.
  Migrations rodam no boot da API. Nunca edite migration já aplicada em produção.

### Domínio

- Transferência = dois `Transacao` (saída + entrada) com o mesmo `TransferenciaId`, gravados num único
  `InsertRange`. Fica fora dos totais de entradas/saídas, mas entra no saldo de cada conta.
- Saldo da conta = `SaldoInicial` + receitas − despesas (agregado no banco por `ITransacaoService.AgregarSaldos`;
  reaproveite o resultado em vez de agregar duas vezes).
- Lançamento fixo: regras `DiaDoMes`, `DiaUtilDoMes`, `UltimoDiaUtil`, `Semanal` (`Recorrencia` +
  `CalendarioDiasUteis` com feriados nacionais bancários). `LancamentoFixoWorker` roda no boot e a cada hora;
  `UltimaOcorrencia` = data até onde já gerou (lançamento excluído pelo usuário não volta). Índice único
  `(LancamentoFixoId, DataTransacao)` impede duplicar. Reativar não gera o período pausado.
- Conta/categoria com lançamentos ou fixos não pode ser excluída (o service avisa; a FK `Restrict` garante).

## Front-end (App.Web)

- Página = `Pages/X.cshtml` (+ PageModel vazio) + `wwwroot/js/pages/x.js` na seção `Scripts`.
  Chamada à API = função em `wwwroot/js/services/xService.js` (`Conta_Listar`, `Conta_Incluir`...) usando
  `Get/Post/Put/Delete` do `core/requester.js`. Service JS novo entra em `Pages/Shared/_JavaScripts.cshtml`.
- Antes de criar helper, procure em `core/functions.js` (`escaparHTML`, `formatarMoeda`, `formatarData`,
  `mostrarAlerta`, `mostrarErroApi`, `abrirModal`/`fecharModal`, `confirmarAcao`, `definirBotaoCarregando`,
  `criarSequenciaBuscas`...).
- **Segurança**: todo texto vindo da API passa por `escaparHTML` antes de ir para HTML. CSP `script-src 'self'`:
  **nenhum** script inline nem `onclick=""` — use `$(...).on(...)` no JS da página.
- Mostrar/ocultar: `$(el).oculto(true|false)` (atributo `hidden`; funciona em SVG). Não use `.prop('hidden')`.
- Busca disparada por filtro: use `criarSequenciaBuscas()` para descartar resposta fora de ordem.
- Botão de gravar: `definirBotaoCarregando($botao, true, 'Salvando...')` antes do `await` (evita duplo envio).
- Visual: tokens de cor/tema em `wwwroot/css/site.css` (mesmo CSS do Angular; `data-theme` light/dark).
  Toda tela tem de funcionar em **390 px** sem rolagem horizontal e nos dois temas. No celular a navegação é a
  bottom-nav (Início, Extrato, Transferir, Contas, Mais).
- Sessão: token no cookie `NF-Token` (enviado como `Authorization: Bearer`); 401 → volta ao login.

## Checklist de funcionalidade nova (ponta a ponta)

1. Domain: entidade/DTOs (`XRequestDTO`, `XDTO`), interface `IXService` em `Interfaces/Application`.
2. Persistence: `DbSet` + configuração no `OnModelCreating` (tamanhos, precisão, índices, FKs `Restrict`) e migration.
3. Application: `XService` (validação → `RegraNegocioException`, filtro por usuário, transação se gravar mais de
   uma coisa, `InsereLog` no fim) e registro em `DependencyInjectionConfig`.
4. Api: `XController` fino com `[Authorize(Policy = ...)]`, rotas `Listar`, `Incluir`, `Alterar/{id:int}` (PUT),
   `Excluir/{id:int}` (DELETE).
5. Web: service JS, página, item de menu em `Pages/Shared/_Layout.cshtml` (topnav + menu "Mais" do celular), CSS.
6. Tests: casos do service em `App.Tests/Services` com `Cenario`/`RepositorioFake` (incluindo isolamento entre
   usuários e mensagens de validação).
7. README: atualize funcionalidades/API se mudou algo visível.

## Comandos

```bash
docker compose up -d                                  # PostgreSQL de dev (localhost:5432, postgres/postgres)
dotnet tool restore
dotnet run --project App.Api                          # https://localhost:7290 (aplica migrations)
dotnet run --project App.Web                          # https://localhost:7280
dotnet build NorteFinance.sln -c Release              # deve ficar sem warnings
dotnet test App.Tests/App.Tests.csproj                # todos verdes antes de commitar
dotnet tool run dotnet-ef migrations has-pending-model-changes --project App.Persistence --startup-project App.Api
```

## Deploy

Push na `main` → GitHub Actions (`.github/workflows/deploy.yml`): testes + checagem de migrations → imagens
`ghcr.io/enzo-allebrand/norte-finance-api|web` → deploy por SSH na VPS (`/opt/stack/apps/norte-finance`,
`deploy/docker-compose.prod.yml`). Caddy: `/api/*` → `norte-finance-api:8080` (prefixo removido), resto →
`norte-finance-web:8080`. Variáveis de produção no `.env` da VPS (modelo em `deploy/.env.example`).
Depois do deploy, confira `https://financeiro.enzoallebrand.dev.br/api/health`.

## Revisão de código — o que olhar

- Filtro por `auth.IdUsuario` em toda consulta/alteração; `[Authorize]` em toda action nova.
- Gravações múltiplas dentro de `ExecuteInTransaction`; nada de ler entidade e gravar muito depois (dados velhos).
- Sem consulta dentro de laço quando dá para agregar no banco; sem agregação repetida na mesma requisição.
- Mensagens ao usuário em português claro, via `RegraNegocioException`; erro técnico nunca vai para a tela.
- Front: `escaparHTML`, sem script inline, responsivo em 390 px, temas claro/escuro, botão desabilitado ao gravar.
