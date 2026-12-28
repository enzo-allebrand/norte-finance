# Próximos passos — próximo deploy

> **Para o assistente de IA que for ler isto:** este é o roteiro do próximo deploy do Norte Finance. Leia antes a skill
> em `.agents/skills/finance/SKILL.md`. Siga as etapas na ordem. **Etapas marcadas com ⚠️ são destrutivas ou
> irreversíveis: mostre o comando ao responsável pelo projeto e só execute depois da confirmação explícita.** Não
> invente valores (IPs, nomes de container, senhas): descubra na VPS com os comandos indicados ou pergunte. **Nunca
> grave senha, chave ou connection string real em arquivo versionado** (o repositório é público), nem as repita em
> commit, PR ou log.

Atualizado em 28/12/2026.

---

## 1. Situação atual

| Item | Estado |
| :--- | :--- |
| Produção | `https://financeiro.enzoallebrand.dev.br` já roda este projeto (commit `19239a8`, de 23/12/2026). |
| CI/CD | `.github/workflows/deploy.yml`: testa em push no `main` e em PR para o `main`. **Push ou merge no `main` publica as imagens e faz o deploy por SSH sozinho.** Não há homologação. |
| Próximo deploy | Branch `feat/agenda-e-lembretes`: agenda de gastos, lembrete diário por notificação e site instalável. |
| Banco | A migration `AgendaELembretes` só cria três tabelas (`DiaSemGasto`, `LembreteConfiguracao`, `InscricaoPush`). Roda quando a API sobe. |
| Configuração nova | Chaves VAPID (`WebPush__*`) no `.env` da VPS. |

Na VPS: stack em `/opt/stack/apps/norte-finance` (`docker-compose.yml` + `.env`), containers `norte-finance-api` e
`norte-finance-web`, PostgreSQL no container `postgres` (banco `norte_finance`), Caddy em `/opt/stack/infra/Caddyfile`.
Confirme na etapa 2 antes de usar.

---

## 2. Antes do merge

Faça tudo isto **antes** do merge, porque o merge já dispara o deploy.

1. Conferir a VPS (só leitura):
   ```bash
   docker ps --format 'table {{.Names}}\t{{.Image}}\t{{.Status}}'
   docker inspect norte-finance-api --format '{{.Image}}'    # anote: imagem atual, para o rollback
   docker inspect norte-finance-web --format '{{.Image}}'
   grep -oE '^[A-Za-z_0-9]+' /opt/stack/apps/norte-finance/.env    # só os nomes, sem mostrar valores
   ```
2. Backup do banco:
   ```bash
   docker exec postgres pg_dump -U postgres -Fc norte_finance > ~/norte_finance_$(date +%F-%H%M).dump
   ls -lh ~/norte_finance_*.dump    # não pode estar vazio
   ```
3. Gerar as chaves VAPID **uma única vez**, fora da pasta do repositório: `npx web-push generate-vapid-keys`. Guarde o
   par no gerenciador de senhas. Trocar as chaves depois desativa os lembretes de todos os aparelhos.
4. Acrescentar ao `/opt/stack/apps/norte-finance/.env` (editar na VPS; manter `chmod 600`):

   | Variável | Valor |
   | :--- | :--- |
   | `WebPush__PublicKey` | chave pública gerada |
   | `WebPush__PrivateKey` | chave privada gerada (segredo) |
   | `WebPush__Subject` | `https://financeiro.enzoallebrand.dev.br` |

   Sem as três, o app funciona e só os lembretes ficam desativados. **Com valores inválidos a API não sobe.**
5. A VPS precisa de saída HTTPS para os serviços de push (Google, Mozilla, Apple e Microsoft). Teste de rede; qualquer
   código HTTP serve: `curl -sI https://fcm.googleapis.com | head -1`

---

## 3. Deploy

1. Abrir o PR de `feat/agenda-e-lembretes` para o `main` e esperar o job `test` passar.
2. ⚠️ Fazer o merge (vai direto para produção).
3. Acompanhar em *Actions*: `test` → `build-and-push` → `deploy`.
4. Na VPS:
   ```bash
   cd /opt/stack/apps/norte-finance
   docker compose ps                 # api e web "healthy"
   docker compose logs --tail 80 api # sem erro; "Lembretes desativados" = faltam as chaves VAPID
   docker exec postgres psql -U postgres -d norte_finance -c '\dt'   # as três tabelas novas
   ```

---

## 4. Conferir depois do deploy

```bash
curl -s https://financeiro.enzoallebrand.dev.br/api/health                         # Healthy
curl -sI https://financeiro.enzoallebrand.dev.br/sw.js | head -8                   # 200, JavaScript
curl -sI https://financeiro.enzoallebrand.dev.br/manifest.webmanifest | head -8    # 200
```

No navegador:

- `/agenda`: registrar um gasto em um dia antigo, marcar e desfazer "Não tive gastos", ver um fixo futuro como "Previsto".
- `/relatorio`: bloco "Por dia".
- `/contas`, `/categorias`, `/fixos` e `/transferencia`: incluir, editar e excluir (os formulários foram centralizados).

No celular, em `/lembretes` (**ainda não testado em aparelho real**):

- **Android** (Chrome e Firefox): ativar e usar "Enviar teste".
- **iPhone** (iOS 16.4 ou mais novo): adicionar à Tela de Início, abrir pelo ícone, ativar e usar "Enviar teste".
- Marcar um horário próximo e confirmar que o lembrete chega com o app fechado.

---

## 5. Rollback

A migration só acrescenta tabelas, então a versão anterior funciona com o banco novo: não é preciso restaurar o backup.

1. No `docker-compose.yml` da VPS, trocar `:latest` por `:19239a864f34f355934e42bdede7c29034d707d5`
   (commit anterior) nas duas imagens e rodar `docker compose pull && docker compose up -d`.
2. Reverter o merge no `main` por PR e, depois do deploy da reversão, voltar a tag para `:latest`.

⚠️ Restaurar o backup apaga o que foi lançado depois dele. Só em caso de dado corrompido.

---

## 6. Pendências de infraestrutura (confirmar na VPS)

- **App Java antigo**: verificar se `financeiro-api`, `financeiro-web`, `kafka-financeiro`, o banco `financeiro` e
  `/opt/stack/apps/financeiro` ainda existem. ⚠️ Remover só com backup (`pg_dump -Fc financeiro`) conferido e confirmação
  explícita.
- **Backup periódico** do banco (cron na VPS), se ainda não houver:
  `0 3 * * * docker exec postgres pg_dump -U postgres -Fc norte_finance > /opt/backups/norte_finance_$(date +\%F).dump`
- **Logs**: erros com código em `LogErro`, auditoria em `LogOperacoes`. A aplicação não apaga logs.

---

## 7. Backlog sugerido

1. Integração bancária: importação de extrato OFX/CSV primeiro; Open Finance só depois.
2. Transferências fixas (hoje o lançamento fixo só gera receita ou despesa).
3. Metas/orçamento por categoria no mês, com alerta na tela inicial.
4. Feriados estaduais/municipais configuráveis no cálculo de dia útil.
5. Troca de senha e "esqueci minha senha" (hoje não há envio de e-mail).
