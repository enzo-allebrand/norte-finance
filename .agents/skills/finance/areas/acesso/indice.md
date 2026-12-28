# Acesso — login, cadastro e sessão

| Tela | JS | Controller | Service |
|------|----|------------|---------|
| `/login` | `pages/login.js` | `LoginController`, `UsuarioController` | `LoginService`, `UsuarioService` |

## Regras

- JWT HS256 emitido pela API, com `sub = "{IdUsuario}.{Perfil}"` e o claim `Permissao`.
- Sessão deslizante (`Jwt:ExpirationMinutes`); "mantenha-me conectado" tem teto fixo (`Jwt:ManterConectadoHoras`) e
  cookie persistente.
- Login responde igual para e-mail inexistente e senha errada. Rate limit próprio em login e cadastro.
- Conta nova começa sem categorias.
- 401 em qualquer tela → limpa a sessão e volta ao login. `guarda-sessao.js` faz o mesmo sem cookie.
- Só `/agenda` guarda o destino (`sessionStorage` `norte_destino`) para o login voltar ao dia da notificação.
- **Sair** cancela a inscrição de push do aparelho antes de apagar o token (`desinscreverAoSair`, limite de 2,5 s).

## Pegadinhas

- No iPhone, o app instalado não compartilha cookies com o Safari: é preciso entrar de novo.
