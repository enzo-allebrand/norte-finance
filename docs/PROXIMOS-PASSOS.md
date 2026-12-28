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
| Próximo deploy | Branch `feat/agenda-e-lembretes`: agenda, lembrete por notificação, site instalável, código por e-mail (cadastro e senha), primeiro acesso, cartão e parcelas, contas a pagar, limites, importação OFX/CSV, painel, cookies e privacidade. |
| Banco | Duas migrations, que rodam quando a API sobe e só acrescentam. `AgendaELembretes`: tabelas `DiaSemGasto`, `LembreteConfiguracao` e `InscricaoPush`. `AcessoCartaoEPlanejamento`: tabelas `CodigoVerificacao`, `ContaPagar` e `Orcamento`, colunas novas em `Usuario`, `Conta` e `Transacao`, e marca como confirmado o e-mail de quem já tem cadastro. |
| Configuração nova | E-mail (`Email__*`, **obrigatório**) e chaves VAPID (`WebPush__*`) no `.env` da VPS. |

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
2. Gerar as chaves VAPID **uma única vez**, fora da pasta do repositório: `npx web-push generate-vapid-keys`. Guarde o
   par no gerenciador de senhas. Trocar as chaves depois desativa os lembretes de todos os aparelhos.
3. Acrescentar ao `/opt/stack/apps/norte-finance/.env` (editar na VPS; manter `chmod 600`):

   | Variável | Valor |
   | :--- | :--- |
   | `WebPush__PublicKey` | chave pública gerada |
   | `WebPush__PrivateKey` | chave privada gerada (segredo) |
   | `WebPush__Subject` | `https://financeiro.enzoallebrand.dev.br` |

   Sem as três, o app funciona e só os lembretes ficam desativados. **Com valores inválidos a API não sobe.**
4. E-mail dos códigos: na conta Gmail que vai enviar, ative a verificação em duas etapas e crie uma **senha de app** em
   `myaccount.google.com/apppasswords`. Acrescente ao mesmo `.env`:

   | Variável | Valor |
   | :--- | :--- |
   | `Email__Usuario` | endereço Gmail que envia |
   | `Email__Senha` | senha de app (segredo; não é a senha da conta) |

   **Sem as duas, ninguém novo se cadastra nem recupera a senha**; quem já tem cadastro continua entrando. Confira a
   saída SMTP da VPS: `timeout 5 bash -c '</dev/tcp/smtp.gmail.com/587' && echo ok`. Alguns provedores bloqueiam a porta.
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
   docker exec postgres psql -U postgres -d norte_finance -c '\dt'   # as seis tabelas novas
   ```

---

## 4. Conferir depois do deploy

```bash
curl -s https://financeiro.enzoallebrand.dev.br/api/health                         # Healthy
curl -sI https://financeiro.enzoallebrand.dev.br/sw.js | head -8                   # 200, JavaScript
curl -sI https://financeiro.enzoallebrand.dev.br/manifest.webmanifest | head -8    # 200
```

No navegador:

- `/login`: entrar com um cadastro que já existia. Não pode pedir código.
- `/login`: criar uma conta com e-mail real, receber o código e concluir o primeiro acesso; depois "Esqueci minha senha".
  Se o código não chegar, veja `docker compose logs api | grep -i e-mail` e a caixa de spam.
- `/contas`: cadastrar um cartão, lançar uma compra parcelada, abrir a fatura e pagar.
- `/importar`: um extrato OFX real do banco (**só foi testado com arquivos de exemplo**).
- `/contas-a-pagar`, `/orcamento` e `/painel`: incluir, pagar e conferir os gráficos.
- Aviso de cookies em janela anônima e `/politica-privacidade`.
- `/agenda`: registrar um gasto em um dia antigo, marcar e desfazer "Não tive gastos", ver um fixo futuro como "Previsto".
- `/relatorio`: bloco "Por dia".
- `/contas`, `/categorias`, `/fixos` e `/transferencia`: incluir, editar e excluir (os formulários foram centralizados).

No celular, em `/lembretes` (**ainda não testado em aparelho real**):

- **Android** (Chrome e Firefox): ativar e usar "Enviar teste".
- **iPhone** (iOS 16.4 ou mais novo): adicionar à Tela de Início, abrir pelo ícone, ativar e usar "Enviar teste".
- Marcar um horário próximo e confirmar que o lembrete chega com o app fechado.

---

## 5. Rollback

As migrations só acrescentam tabelas e colunas com valor padrão, então a versão anterior funciona com o banco novo. Ela
não conhece cartões: mostra cada um como conta comum e o soma ao saldo total.

1. No `docker-compose.yml` da VPS, trocar `:latest` por `:19239a864f34f355934e42bdede7c29034d707d5`
   (commit anterior) nas duas imagens e rodar `docker compose pull && docker compose up -d`.
2. Reverter o merge no `main` por PR e, depois do deploy da reversão, voltar a tag para `:latest`.

---

## 6. Pendências de infraestrutura (confirmar na VPS)

- **App Java antigo**: verificar se `financeiro-api`, `financeiro-web`, `kafka-financeiro`, o banco `financeiro` e
  `/opt/stack/apps/financeiro` ainda existem. ⚠️ Remover só com confirmação explícita.
- **Logs**: erros com código em `LogErro`, auditoria em `LogOperacoes`. A aplicação não apaga logs.

---

## 7. Backlog sugerido

1. Excluir o cadastro e exportar os dados pela tela (hoje é por e-mail, como diz a política de privacidade).
2. Open Finance (sincronização automática com o banco).
3. Transferências fixas (hoje o lançamento fixo só gera receita ou despesa).
4. Feriados estaduais/municipais configuráveis no cálculo de dia útil.
