# Arquitetura, convenções, build e deploy

Detalhe de API, modelo de dados e operação: `README.md` na raiz. Aqui fica o que é preciso para alterar sem quebrar.

## Camadas

```
App.Api             Controllers finas, Startup (DI, JWT, rate limit, CORS), Erros/, Auth/, Workers/
App.Application     Services (regra de negócio + auditoria)
App.Domain          Entities, DTOs, Enums, Exceptions, Interfaces (Application, Repositories, Infrastructure)
App.Persistence     AppDbContext, RepositoryBase<T>, UnitOfWork, Migrations
App.Infrastructure  Serviços externos: Web Push e e-mail (SMTP)
App.Common          Utilitários sem dependência (Criptografia, JsonLog, Texto, Valores, CalendarioDiasUteis)
App.Web             Razor Pages "casca" + jQuery: o conteúdo vem da API via JS (wwwroot/js)
App.Tests           xUnit v3 + NSubstitute, RepositorioFake<T> em memória, fixture Cenario
```

Projeto novo na solução também precisa entrar no `Dockerfile.api` (dois `COPY`).

## Fluxo de uma requisição

1. A action só faz `Ok(RetornoApi.Sucesso(_service.X(request, ObterAuth(), ObterIp()), "Mensagem."))`.
2. O service recebe `AuthData auth` (+ `string? ip` quando grava) e filtra por `auth.IdUsuario`.
3. `RegraNegocioException` → 400 `aviso`; `NaoAutenticadoException` → 401; `AcessoNegadoException` → 403.
4. Exceção não tratada: `LogErroActionFilter` → `ErroApi`: 500 genérico + código do `LogErro`. Índice único →
   409 (`[MensagemConflito("...")]` na action); `DbUpdateConcurrencyException` ou FK violada em corrida → 409.
5. `RenovarTokenFilter` põe token renovado em toda resposta autenticada.

## Persistência

- `IRepositoryBase<T>.Query(where)` é **AsNoTracking**. Para alterar: leia, altere e chame `Update(entidade)`.
  Sem `Include` em entidade que vai ser alterada (o `Update` anexa o grafo).
- Cada `Insert/Update/Remove` já faz `SaveChanges`. Gravação múltipla atômica:
  `_unitOfWork.ExecuteInTransaction(...)` (aninhar é seguro; no rollback o ChangeTracker é limpo).
- Em rotina que percorre vários usuários com um só contexto, grave dentro de `ExecuteInTransaction` mesmo que
  seja uma gravação: sem a limpeza do ChangeTracker, a falha de um derruba os seguintes.
- Concorrência otimista entre rotina e usuário: `public uint Versao` + `.IsRowVersion()` (`xmin`; o Npgsql não
  gera coluna). Em uso em `LancamentoFixo`, `LembreteConfiguracao`, `CodigoVerificacao`, `ContaPagar` e `Usuario`.
- **"Consulta e só grava se não existir" sem índice único:** use `_unitOfWork.ExecuteExclusivo(idUsuario, ...)`, com a
  consulta dentro da ação (as operações do usuário esperam umas pelas outras). Em uso na importação, na transferência,
  no primeiro acesso e nas inscrições de push.
- `DateTime` sem fuso, horário de Brasília (container com `TZ=America/Sao_Paulo`). Só data: `DateOnly`.
- `decimal` com `HasPrecision(12, 2)`. Enums gravados como letra (`R`, `D`, `A`); `RegraRecorrencia` como int.
- Mudou entidade ou `AppDbContext` → gere migration (o CI barra modelo sem migration). Elas rodam no boot da
  API. Nunca edite migration já aplicada em produção.

## Rotinas (`App.Api/Workers`)

O worker só agenda e cria o scope; a regra fica no service e recebe a data/hora por parâmetro (testável).

| Worker | Quando | Service |
|--------|--------|---------|
| `LancamentoFixoWorker` | no boot e a cada hora | `LancamentoFixoService.GerarPendentes` |
| `CofrinhoWorker` | no boot e a cada hora | `CofrinhoService.Render` |
| `LembreteWorker` | a cada 30 s, se houver chaves VAPID | `LembreteService.EnviarPendentes` |

## Front-end (App.Web)

- Página = `Pages/X.cshtml` + PageModel vazio + `wwwroot/js/pages/x.js` na seção `Scripts`. Service JS novo entra
  em `Pages/Shared/_JavaScripts.cshtml`.
- **Função usada por mais de uma página mora em `wwwroot/js/core/`**; a página só tem o que é dela. Antes de criar
  helper, procure em:

  | Arquivo | O que tem |
  |---------|-----------|
  | `functions.js` | moeda, datas (`hojeIso`, `dataParaIso`, `dataIsoValida`, `NOMES_MESES`), alertas, modal, `mostrarDesfazer`, `consumirParametroUrl`, `criarSequenciaBuscas`, `htmlLinhaFeed`, `htmlEtiquetaVencimento`, `htmlBarraLimite`, `htmlBotaoEditar`/`Excluir`, `valorComSinal`, `salvarArquivo`, `compartilharArquivo`, `lerArmazenado`/`gravarArmazenado` |
  | `datas.js` | troca todo `<input type="date">` por um campo em dd/mm/aaaa (o nativo segue o idioma do navegador); as páginas seguem usando `.val()` em aaaa-mm-dd e o `change`. `datasValidas(raiz)` antes de gravar (o `salvarNoModal` já chama). Não use `datetime-local`: data e hora em campos separados |
  | `valores.js` | `<input type="text" data-moeda>`: máscara de centavos (1250 vira 12,50); `.val()` devolve "12.50" e aceita número. `data-moeda="negativo"` aceita sinal. Campo criado depois de a página carregar: `ativarCampoValor(campo)`. Não use `type="number"` para dinheiro |
  | `formularios.js` | `htmlOpcoes`, `marcarTipoNoModal`, `preencherCategoriasDoTipo`, `contasSemCartao`, `contasSemCofrinho`, `salvarNoModal`, `confirmarExclusao` |
  | `lancamentos.js` | formulário e linha de lançamento, parcelas, sugestões |
  | `regras-categoria.js` | modal da regra de categoria (`_ModalRegraCategoria`) |
  | `pdf-relatorio.js`, `visualizador-pdf.js` | gera e mostra o PDF (`_VisualizadorPdf`); as bibliotecas ficam em `wwwroot/lib` |
  | `graficos.js` | `desenharGrafico` |
  | `requester.js` | `Get`/`Post`/`Put`/`Delete`, `montarQueryString`, `extrairDadosRetorno` |

- Topo de modal (título + fechar): `<partial name="_ModalTopo" model='("idDoTitulo", "Título")' />`.
- `htmlLinhaFeed` escapa título, meta e valor; `icone`, `etiquetas` e `acoes` são HTML pronto (escape antes).
- **Formulário e linha de lançamento são compartilhados** por extrato e agenda: `_ModalLancamento.cshtml` +
  `core/lancamentos.js`. Não duplique na página.
- Mostrar/ocultar: `$(el).oculto(true|false)`, nunca `.prop('hidden', ...)`.
- `id="conteudo"` é do `<main>` do layout: não reutilize em página (ocultá-lo esconde a tela inteira).
- Busca disparada por filtro e recarga de lista depois de gravar usam `criarSequenciaBuscas()`; botão que depende de
  dados carregados nasce `disabled` no `.cshtml`; botão de gravar usa `definirBotaoCarregando` antes
  do `await`.
- Navegação: topnav no desktop; no celular, bottom-nav (Início, Agenda, Extrato, Contas, Mais). Tela que mora no
  "Mais" entra também na lista de `marcarNavegacaoAtiva` (`core/layout.js`). O topnav está no limite de largura
  entre 781 e 1000 px: confira nessa faixa ao mexer.
- A CSP bloqueia `eval`: em teste de navegador, `wait_for_function` do Playwright falha; faça polling.

## Comandos

```bash
docker compose up -d                                  # PostgreSQL de dev (localhost:5432)
dotnet tool restore
dotnet run --project App.Api --launch-profile https   # https://localhost:7290 (aplica migrations)
dotnet run --project App.Web --launch-profile https   # https://localhost:7280
dotnet build NorteFinance.sln -c Release              # sem warnings
dotnet test App.Tests/App.Tests.csproj                # tudo verde antes de commitar
dotnet tool run dotnet-ef migrations add NomeDaMudanca --project App.Persistence --startup-project App.Api
dotnet tool run dotnet-ef migrations has-pending-model-changes --project App.Persistence --startup-project App.Api
```

Editou arquivo de `wwwroot` com o Web rodando e a página travou ao carregar? Recompile e reinicie o App.Web.

## Deploy

Push na `main` → GitHub Actions (`.github/workflows/deploy.yml`): testes + checagem de migrations → imagens no
GHCR → deploy por SSH na VPS (`deploy/docker-compose.prod.yml`). O Caddy manda `/api/*` para a API e o resto para
o Web. Variáveis no `.env` da VPS (modelo em `deploy/.env.example`). Depois, confira `/api/health`.

## Revisão de código — o que olhar

- Filtro por `auth.IdUsuario` e `[Authorize]` em tudo que é novo.
- Gravações múltiplas em `ExecuteInTransaction`; sem consulta dentro de laço; sem agregação repetida.
- Mensagem em português claro via `RegraNegocioException`; erro técnico nunca vai para a tela.
- Front: `escaparHTML`, sem script inline, 390 px, dois temas, botão desabilitado ao gravar.
