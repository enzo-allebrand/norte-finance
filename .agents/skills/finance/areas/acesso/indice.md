# Acesso — login, cadastro, senha, sessão e privacidade

| Tela | JS | Controller | Service |
|------|----|------------|---------|
| `/login` (entrar, criar conta, confirmar, recuperar, redefinir) | `pages/login.js` | `LoginController`, `UsuarioController` | `LoginService`, `UsuarioService`, `CodigoVerificacaoService` |
| `/minha-conta` | `pages/minha-conta.js` | `UsuarioController` | `UsuarioService.AlterarSenha` |
| Modal de primeiro acesso (`_ModalPrimeiroAcesso`) | `core/primeiro-acesso.js` | `UsuarioController` | `UsuarioService.ConcluirPrimeiroAcesso` |
| `/politica-privacidade` | — | — | — |

E-mail: `IEmailSender` → `App.Infrastructure/Email/SmtpEmailSender` (MailKit, seção `Email`).

## Regras

- JWT HS256 emitido pela API, com `sub = "{IdUsuario}.{Perfil}"` e o claim `Permissao`.
- Sessão deslizante (`Jwt:ExpirationMinutes`); "mantenha-me conectado" tem teto fixo (`Jwt:ManterConectadoHoras`) e
  cookie persistente.
- Login responde igual para e-mail inexistente e senha errada. Rate limit próprio em login e cadastro.
- **Cadastro não abre sessão:** envia um código de 6 dígitos e só entra depois de `ConfirmarEmail` (e-mail + código +
  senha). Login de cadastro pendente devolve "pendente" e manda um código. Cadastro nunca confirmado pode ser refeito
  por qualquer pessoa: por isso a confirmação confere a senha antes do código.
- **Código** (`CodigoVerificacaoService`): só o hash é gravado; vale 15 min, 5 tentativas, um envio por minuto e 10 por
  24 h. Se o e-mail falha, o código é descartado e dá para pedir outro na hora.
- **Trocar ou redefinir a senha derruba as outras sessões:** `Usuario.VersaoSessao` sobe e a API recusa token com o claim
  `versao_sessao` antigo.
- **Recuperação responde igual, e no mesmo tempo, para e-mail sem cadastro:** a requisição só enfileira
  (`FilaRecuperacaoSenha`) e o `RecuperacaoSenhaWorker` envia. Falha de envio aparece só no log.
- **`LimiteSolicitante`** (em memória): 5 pedidos e 10 tentativas por rede + e-mail em 24 h, para quem só conhece o
  e-mail não gastar os limites da conta.
- Trocar ou redefinir a senha também apaga as inscrições de push dos outros aparelhos (`EndpointAtual` é mantido); cada um
  se inscreve de novo ao entrar.
- Sem `Email__Usuario`/`Email__Senha`: em Development o código sai no console da API; em produção o envio é recusado
  com aviso.
- **Primeiro acesso:** a modal aparece para quem não tem conta cadastrada e grava contas e categorias escolhidas numa
  transação só. "Agora não" vale até fechar o navegador.
- **Cookies:** `core/consentimento.js` + `lib/cookieconsent` (a mesma biblioteca do Portal do Servidor). Só há cookies
  essenciais. Criou cookie ou chave de armazenamento, serviço externo ou dado pessoal novo → atualize a tabela do
  `consentimento.js` **e** a `PoliticaPrivacidade.cshtml`.
- 401 em qualquer tela → limpa a sessão e volta ao login. `guarda-sessao.js` faz o mesmo sem cookie.
- Só `/agenda` guarda o destino (`sessionStorage` `norte_destino`) para o login voltar ao dia da notificação.
- **Sair** cancela a inscrição de push do aparelho antes de apagar o token (`desinscreverAoSair`, limite de 2,5 s).

## Pegadinhas

- O aviso de cookies não aparece em navegador automatizado (`navigator.webdriver`): é da biblioteca.
- No iPhone, o app instalado não compartilha cookies com o Safari: é preciso entrar de novo.
