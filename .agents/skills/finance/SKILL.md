---
name: finance
description: >
  Mapa vivo do Norte Finance — app de finanças pessoais em .NET 10, Razor Pages, jQuery e PostgreSQL/EF Core.
  Use SEMPRE que o trabalho envolver este repositório: criar ou alterar tela, corrigir bug, revisar código,
  mexer em migrations, testes, deploy ou commits. Cobre login/sessão, código por e-mail, senha, primeiro acesso,
  cookies e privacidade, início, contas, cartão de crédito, fatura, parcelas, categorias, lançamentos, extrato,
  importação OFX/CSV, categoria automática, cofrinho (troco e CDI), transferências, lançamentos fixos, contas a pagar, limites por categoria, painel com
  gráficos, agenda de gastos, "Não tive gastos", lembretes, notificações push, app instalável (PWA) e relatório. Identifique a área, consulte o índice ANTES de alterar código e
  proponha registrar aprendizados ao final.
---

# Norte Finance — mapa por área

Skill roteadora. Guarda **como o app está organizado e como cada módulo funciona ponta a ponta**, separado por
área. Dois usos: **consultar** o módulo certo antes de mexer e **alimentar** a base com o que foi aprendido.

O Norte Finance é um app de finanças pessoais: um front (App.Web, Razor Pages + jQuery) sobre uma API (App.Api,
.NET 10) que persiste em PostgreSQL (EF Core). Cada usuário só enxerga os próprios dados.

## Roteamento — descobrir a área (FAÇA PRIMEIRO)

1. **Infira a área** pela tarefa e pelos arquivos:
   - login, cadastro, código por e-mail, senha, sessão, token, primeiro acesso, consentimento de cookies,
     política de privacidade → Acesso;
   - lançamento, extrato, importação OFX/CSV, transferência, saldo, lançamento fixo, recorrência, dia útil →
     Lançamentos;
   - cartão, fatura, parcela, conta a pagar, boleto, limite por categoria → Cartão e planejamento;
   - agenda, calendário, diário de gastos, "Não tive gastos", lembrete, notificação, push, PWA, service
     worker → Agenda e lembretes;
   - conta, cofrinho, troco, rendimento, CDI, categoria, regra de categoria, tela inicial → Cadastros e início;
   - relatório, exportação CSV, impressão, PDF, painel, gráfico → Relatório e painel.
2. **Banco, camadas, front, testes ou deploy** → `arquitetura.md`. **Autorização, dados sensíveis, CSP,
   segredos** → `seguranca.md`.
3. **Tenho certeza de 1 área** → abra `areas/<area>/indice.md` e siga.
4. **Não achei / ambíguo** → **PARE e pergunte** antes de executar.

## Áreas

| Área | Arquivo | Telas |
|------|---------|-------|
| Arquitetura, convenções, build e deploy | `arquitetura.md` | — |
| Segurança e segredos | `seguranca.md` | — |
| Acesso | `areas/acesso/indice.md` | `/login`, `/minha-conta`, `/politica-privacidade` |
| Lançamentos | `areas/lancamentos/indice.md` | `/transacoes`, `/importar`, `/transferencia`, `/fixos` |
| Cartão e planejamento | `areas/planejamento/indice.md` | `/contas/fatura`, `/contas-a-pagar`, `/orcamento` |
| Agenda e lembretes | `areas/agenda/indice.md` | `/agenda`, `/lembretes` |
| Cadastros e início | `areas/cadastros/indice.md` | `/`, `/contas`, `/categorias` |
| Relatório e painel | `areas/relatorio/indice.md` | `/relatorio`, `/painel` |

Cada `indice.md` traz o caminho tela → JS → controller → service → entidade, as regras e as pegadinhas.

## Antes de alterar (OBRIGATÓRIO)

1. **Entenda o comportamento atual** no índice da área.
2. **Classifique a mudança:** correção de bug real pode seguir; mudança de regra de negócio → **confirme antes**.
3. **Rastreie o impacto.** Um lançamento aparece em início, extrato, agenda, relatório, painel, fatura, limite da
   categoria e saldo da conta.
4. **Produção:** nada destrutivo (DROP, `docker volume rm`, `migrations remove` de migration já aplicada) sem
   backup e confirmação explícita do responsável. Push na `main` publica em produção.
5. **Commit e push só quando pedidos.** Use a identidade git configurada por quem está trabalhando.
6. **Na dúvida, pergunte; não assuma.**

## Convenções (resumo — detalhe em `arquitetura.md`)

- **Camadas:** `App.Api` → `App.Application` → `App.Domain` ← `App.Persistence` / `App.Infrastructure`;
  `App.Common` tem utilitários. Application não referencia EF Core nem HTTP.
- **Nomes de ponta a ponta:** tela `x` → `js/pages/x.js` → `js/services/xService.js` → `XController` →
  `IXService`/`XService` → `XDTO`. Service novo entra em `App.Application/DependencyInjectionConfig.cs`.
- **Controller fina**, com `[Authorize(Policy = nameof(TipoUsuario.Usuario))]`, sem try/catch.
- **Todo service filtra por `auth.IdUsuario`**; mensagem ao usuário = `RegraNegocioException`.
- **Toda gravação registra auditoria** com `InsereLog`, depois que a operação deu certo.
- **Front:** `escaparHTML` em todo texto da API, nenhum script inline, cores pelos tokens do `site.css`,
  funcionando em 390 px e nos temas claro e escuro.
- **Não introduza** MediatR, AutoMapper, repositório por entidade, framework de front nem async sem E/S real.

## Checklist de funcionalidade nova

1. Domain: entidade, DTOs e interface.
2. Persistence: `DbSet`, configuração no `OnModelCreating` e migration.
3. Application: service (validação, filtro por usuário, transação, log) e registro na DI.
4. Api: controller com as rotas `Listar`, `Incluir`, `Alterar/{id:int}`, `Excluir/{id:int}`.
5. Web: service JS, página, item de menu (topnav e, no celular, bottom-nav ou "Mais") e CSS.
6. Tests: regras, mensagens e isolamento entre usuários.
7. README e o `indice.md` da área.

## Protocolo de captura (registrar aprendizados)

Ao aprender ou corrigir uma regra, **proponha** registrar (mostre o texto e o destino; grave após o "ok"):
1. Regra de um módulo → `indice.md` da área. Regra transversal → `arquitetura.md` ou `seguranca.md`.
2. Escreva **regra viva** (Regras / Pegadinhas), sem histórico cronológico.
3. **Preferência pessoal não entra aqui** (autor de commit, e-mail, estilo de resposta, permissões): esta skill
   é compartilhada por quem clona o projeto. Guarde na memória local do seu assistente.
