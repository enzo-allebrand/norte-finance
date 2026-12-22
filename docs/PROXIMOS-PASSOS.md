# Próximos passos — colocar o Norte .NET em produção

> **Para o assistente de IA que for ler isto:** este documento é o roteiro para substituir o app de finanças em
> Java/Angular (repositório `enzo-allebrand/poo-faculdade`, em produção em `https://financeiro.enzoallebrand.dev.br`)
> por este projeto (`enzo-allebrand/norte-finance`, .NET 10 + Razor Pages). Leia o `README.md` da raiz para a
> arquitetura. Siga as etapas na ordem. **Etapas marcadas com ⚠️ são destrutivas ou irreversíveis: mostre o comando
> ao Enzo e só execute depois de ele confirmar explicitamente.** Não invente valores (IPs, nomes de container, senhas):
> descubra na VPS com os comandos de verificação indicados ou pergunte.

Escrito em 22/12/2026, junto com o commit que adicionou relatório e lançamentos fixos.

---

## 1. Situação atual

| Item | Estado |
| :--- | :--- |
| Código | Completo no `main` deste repositório: login/cadastro, início, extrato, transferência, contas, categorias, **lançamentos fixos** e **relatório** (PDF/CSV). |
| Testes | 170+ testes xUnit passando (`dotnet test App.Tests/App.Tests.csproj`). |
| Banco | **Novo e vazio** (decisão do Enzo): não há migração de dados do app Java. As tabelas são criadas pelas migrations EF ao subir a API. Os usuários do app Java vão precisar criar conta de novo. |
| Kafka | **Removido** (decisão do Enzo). Lançamentos são gravados direto no banco. |
| CI/CD | `.github/workflows/deploy.yml`: testa em todo push/PR; no `main` publica as imagens `ghcr.io/enzo-allebrand/norte-finance-api` e `-web` e, **se os secrets existirem**, faz deploy por SSH. Hoje os secrets **ainda não foram cadastrados** neste repositório, então o deploy é pulado. |
| Produção | Ainda roda o app Java. Nada foi alterado na VPS. |

### O que se sabe da VPS (pelo repositório antigo `poo-faculdade/deploy`)

- Stack de cada app em `/opt/stack/apps/<app>/docker-compose.yml` + `.env`.
- App Java em `/opt/stack/apps/financeiro` com os containers `financeiro-api` (porta 8080), `financeiro-web` (nginx, porta 80) e
  `kafka-financeiro` (volume `kafka_financeiro_data`). Chaves RSA do JWT antigo em `/opt/stack/apps/financeiro/keys`.
- Redes Docker externas: `web_proxy` (Caddy ↔ apps) e `db_internal` (apps ↔ PostgreSQL).
- PostgreSQL compartilhado num container chamado **`postgres`** (o README antigo usa `docker exec postgres pg_dump -U postgres ...`).
  Banco do app Java: **`financeiro`**.
- Caddy em `/opt/stack/infra/Caddyfile`, bloco `financeiro.enzoallebrand.dev.br` com `handle_path /api/*` → API e o resto → Web.
- Deploy automático: GitHub Actions entra por SSH (`VPS_HOST`, `VPS_USER`, `VPS_SSH_KEY`, `VPS_KNOWN_HOSTS`) e roda
  `docker compose pull && docker compose up -d`.

**Confirme tudo isso antes de usar** (etapa 2). Se algo for diferente, adapte os comandos.

---

## 2. Reconhecimento da VPS (só leitura)

```bash
docker ps --format 'table {{.Names}}\t{{.Image}}\t{{.Status}}\t{{.Networks}}'
docker network ls
ls -la /opt/stack/apps/ /opt/stack/apps/financeiro/
cat /opt/stack/apps/financeiro/docker-compose.yml
grep -n -A20 "financeiro.enzoallebrand.dev.br" /opt/stack/infra/Caddyfile
docker exec postgres psql -U postgres -c '\l'          # lista os bancos (confirma "financeiro")
docker exec postgres psql -U postgres -c '\du'         # lista os usuários do banco
docker volume ls | grep -i financeiro
cat ~/.docker/config.json 2>/dev/null | grep -o '"ghcr.io"'   # VPS já logada no GHCR?
free -m; df -h /
```

Anote: nome real do container do PostgreSQL e usuário admin, nomes das redes, caminho do Caddyfile e como o Caddy é
recarregado (container `caddy`? serviço systemd?).

---

## 3. Banco de dados novo

Gere uma senha forte (ex.: `openssl rand -base64 32 | tr -d '/+=' | cut -c1-32`) e guarde no gerenciador de senhas do Enzo.

```bash
docker exec -it postgres psql -U postgres -c "CREATE USER norte_finance WITH PASSWORD '<SENHA>';"
docker exec -it postgres psql -U postgres -c "CREATE DATABASE norte_finance OWNER norte_finance;"
docker exec -it postgres psql -U postgres -d norte_finance -c "REVOKE ALL ON SCHEMA public FROM PUBLIC; GRANT ALL ON SCHEMA public TO norte_finance;"
```

- Não crie tabelas à mão: a API roda as migrations (`Database.Migrate()`) ao subir.
- O usuário `norte_finance` não precisa ser superusuário.

---

## 4. Segredos

| Variável | Como gerar | Observação |
| :--- | :--- | :--- |
| `ConnectionStrings__DefaultConnection` | `Host=postgres;Port=5432;Database=norte_finance;Username=norte_finance;Password=<SENHA>` | `Host` = nome do container do PostgreSQL na rede `db_internal`. |
| `Jwt__Secret` | `openssl rand -base64 48` | ≥ 32 bytes. A API **não sobe** em produção com chave curta ou contendo `SUBSTITUA`/`troque`. Trocar depois derruba todas as sessões. |
| `Jwt__ExpirationMinutes` | opcional, padrão `300` | Sessão comum (renovada a cada requisição). |
| `Jwt__ManterConectadoHoras` | opcional, padrão `168` | Teto do "Mantenha-me conectado". |
| `ForwardedHeaders__ProxiesConfiaveis__0` | opcional | Só se o Caddy **não** estiver numa rede privada (10/8, 172.16/12, 192.168/16). Ex.: `172.18.0.0/16`. |

Não existe mais par de chaves RSA (o app Java usava `keys/privateKey.pem`): o JWT agora é HMAC com `Jwt__Secret`.

---

## 5. GitHub (repositório `enzo-allebrand/norte-finance`)

1. **Secrets do Actions** (Settings → Secrets and variables → Actions). São os mesmos do repositório `poo-faculdade`,
   mas secrets não podem ser copiados: o Enzo precisa colar os valores de novo.
   - `VPS_HOST`, `VPS_USER`, `VPS_SSH_KEY` (chave privada sem senha, a mesma autorizada no `~/.ssh/authorized_keys` da VPS)
   - `VPS_KNOWN_HOSTS` (recomendado; saída de `ssh-keyscan -H <host>`)
2. **Workflow permissions**: Settings → Actions → General → "Read and write permissions" (o job publica no GHCR com o `GITHUB_TOKEN`).
3. Rodar o workflow uma vez (push no `main` ou *Actions → Build, Test and Deploy Norte Finance → Run workflow*) para publicar as imagens.
4. **Pacotes no GHCR** (`github.com/enzo-allebrand?tab=packages`): as imagens novas nascem privadas. Ou a VPS faz
   `docker login ghcr.io` com um token `read:packages` (se ainda não estiver logada), ou o Enzo torna os pacotes públicos.

---

## 6. Subir o Norte na VPS (em paralelo ao app Java)

```bash
sudo mkdir -p /opt/stack/apps/norte-finance && cd /opt/stack/apps/norte-finance
# docker-compose.yml = conteúdo de deploy/docker-compose.prod.yml deste repositório
# .env = modelo de deploy/.env.example preenchido com os valores da etapa 4
chmod 600 .env
docker compose pull
docker compose up -d
docker compose logs -f api      # esperar "Application started" (as migrations rodam antes)
docker compose ps               # api e web "healthy"
docker exec norte-finance-api wget -qO- http://localhost:8080/health   # Healthy
docker exec postgres psql -U postgres -d norte_finance -c '\dt'         # tabelas Usuario, Conta, Transacao, LancamentoFixo...
```

Se a API não subir: `docker compose logs api`. Causas comuns: connection string (host/senha), `Jwt__Secret` ausente ou
curto, container sem a rede `db_internal`.

Memória: os limites do compose são `api` 256 MB e `web` 128 MB (o app Java usava ~1 GB somando Kafka). Ajuste se o
`docker stats` mostrar a API perto do limite.

---

## 7. Trocar o tráfego no Caddy

1. Backup: `cp /opt/stack/infra/Caddyfile /opt/stack/infra/Caddyfile.bak-$(date +%F)`.
2. No bloco `financeiro.enzoallebrand.dev.br`, trocar os upstreams (modelo completo em `deploy/Caddyfile.example`):
   - `reverse_proxy financeiro-api:8080` → `reverse_proxy norte-finance-api:8080` (dentro do `handle_path /api/*`)
   - `reverse_proxy financeiro-web:80` → `reverse_proxy norte-finance-web:8080`
3. Validar e recarregar (ajuste ao jeito que o Caddy roda na VPS):
   ```bash
   docker exec caddy caddy validate --config /etc/caddy/Caddyfile
   docker exec caddy caddy reload --config /etc/caddy/Caddyfile
   ```
4. Testar de fora:
   ```bash
   curl -s https://financeiro.enzoallebrand.dev.br/api/health      # Healthy
   curl -sI https://financeiro.enzoallebrand.dev.br/login | head -5  # 200 e Content-Security-Policy
   ```
5. Teste manual no celular e no computador: criar conta, conta "Corrente", lançamento, transferência, lançamento fixo
   (ex.: salário no último dia útil com início no mês passado — deve aparecer no extrato com a etiqueta "Fixo") e
   relatório (Imprimir/PDF e CSV).

**Rollback** (se algo der errado): restaurar o `Caddyfile.bak-*` e recarregar o Caddy. O app Java continua rodando até a etapa 8.

---

## 8. Desligar o app Java

Só depois de o Enzo usar o app novo e confirmar que está tudo certo (sugestão: alguns dias).

1. Backup final do banco antigo (guardar fora da VPS também):
   ```bash
   docker exec postgres pg_dump -U postgres -Fc financeiro > ~/backup_financeiro_java_$(date +%F).dump
   ls -lh ~/backup_financeiro_java_*.dump
   ```
2. Parar a stack antiga: `cd /opt/stack/apps/financeiro && docker compose down`
3. ⚠️ Apagar o volume do Kafka: `docker volume rm financeiro_kafka_financeiro_data` (confira o nome exato em `docker volume ls`).
4. ⚠️ Apagar o banco antigo (só com o backup do passo 1 conferido):
   ```bash
   docker exec -it postgres psql -U postgres -c "DROP DATABASE financeiro;"
   # e o usuário dele, se for exclusivo do app Java (ver .env antigo): DROP USER <usuario>;
   ```
5. ⚠️ Apagar a pasta antiga (contém as chaves RSA do JWT Java): `sudo rm -rf /opt/stack/apps/financeiro`
6. Imagens e pacotes antigos: `docker image prune -a` na VPS; no GitHub, apagar os pacotes `financeiro-api`/`financeiro-web`
   se não forem mais usados; no repositório `poo-faculdade`, desativar o workflow de deploy (senão um push nele
   republica o app Java — a stack não existirá mais, mas o job falharia).

---

## 9. Depois da troca

- **Backup periódico** do banco novo (cron na VPS):
  `0 3 * * * docker exec postgres pg_dump -U postgres -Fc norte_finance > /opt/backups/norte_finance_$(date +\%F).dump`
  (e apagar os antigos, ex.: `find /opt/backups -name 'norte_finance_*.dump' -mtime +30 -delete`).
- **Logs**: erros com código ficam na tabela `LogErro` (`SELECT * FROM "LogErro" ORDER BY "DataHora" DESC LIMIT 20;`),
  auditoria em `LogOperacoes`. A aplicação não apaga logs; expurgar manualmente se crescer.
- **Lançamentos fixos** rodam dentro da API (a cada hora e ao subir). Se a API ficar parada, ao voltar ela lança o que
  venceu no período. O fuso é `America/Sao_Paulo` (definido no Dockerfile).
- Manter o `main` protegido: todo push no `main` vai para produção (não há homologação).

---

## 10. Backlog sugerido

1. **Integração bancária** — ver `docs/estudo-integracao-bancaria.md`. Recomendação: começar pela importação de
   extrato OFX/CSV (fase 1), depois um endpoint de ingestão com token pessoal para automações do celular (fase 2) e só
   então avaliar o Meu Pluggy (Open Finance) com webhook (fase 3).
2. Transferências fixas (ex.: guardar X na reserva todo mês) — hoje o lançamento fixo só gera receita ou despesa.
3. Metas/orçamento por categoria no mês, com alerta na tela inicial.
4. Feriados estaduais/municipais configuráveis no cálculo de dia útil.
5. Troca de senha e "esqueci minha senha" (hoje não há envio de e-mail).

---

## 11. Como trabalhar no código (para o assistente)

- Arquitetura e convenções: seção "Arquitetura" do `README.md` (mesmo padrão do Portal do Servidor: controller fina →
  service com regra e log → `IRepositoryBase<T>`; mensagem ao usuário = `RegraNegocioException`).
- Rodar local: seção "Como rodar localmente" do `README.md` (`docker compose up -d` sobe um PostgreSQL de dev).
- Alterou entidade/`AppDbContext`? `dotnet tool run dotnet-ef migrations add <Nome> --project App.Persistence --startup-project App.Api`
  (o CI barra modelo sem migration).
- Antes de commitar: `dotnet build NorteFinance.sln` e `dotnet test App.Tests/App.Tests.csproj`.
- Front: toda tela nova precisa funcionar em 390 px de largura (sem rolagem horizontal) e nos temas claro e escuro;
  texto vindo da API sempre por `escaparHTML`; sem script inline (CSP).
- **Commits neste repositório:** autor `Enzo Allebrand <enzoedu445@gmail.com>`, **sem** linha `Co-Authored-By`
  (`git -c user.name="Enzo Allebrand" -c user.email="enzoedu445@gmail.com" commit ...`). Só faça push quando o Enzo pedir.
