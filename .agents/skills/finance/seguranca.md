# Segurança e segredos

- **Segredos fora do repositório** (é público): senha, connection string real, `Jwt:Secret` e `WebPush:PrivateKey`
  nunca em arquivo versionado. Local: `App.Api/appsettings.Development.json` (ignorado pelo git). Produção: `.env`
  na VPS.
- **IDOR:** id de outro usuário = "não encontrado", nunca 403. O id do usuário vem do token, nunca do corpo.
  Teste sempre com `Cenario.OutroUsuario`.
- **`[Authorize]` em toda action:** `ControllersSegurancaTests` falha se faltar.
- **XSS:** todo texto da API passa por `escaparHTML`. CSP `script-src 'self'`: sem script inline nem `onclick=""`.
- **Token** no cookie `NF-Token`, enviado em `Authorization: Bearer`; a API não lê cookies.
- **Logs:** `JsonLog` mascara campos com nome sigiloso; use `[NaoLogar]` nos demais.
- **SSRF no push:** a API faz POST no endpoint enviado pelo navegador. `InscricaoPushValidador` só aceita hosts dos
  serviços de push conhecidos, e o HttpClient não segue redirecionamento. Navegador novo não suportado → inclua o
  host exato na lista; nunca afrouxe para qualquer domínio.
- **Endpoint de push é dado sensível:** vai no corpo (não na URL) e no log aparece só o host.
- **Notificação não mostra valores:** ela aparece na tela bloqueada.
