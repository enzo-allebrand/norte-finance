namespace App.Domain.Enums;

// Perfil do usuário no token (claim "Permissao" = nome do enum). Cada valor vira uma policy de
// autorização com o mesmo nome no Startup: [Authorize(Policy = nameof(TipoUsuario.Usuario))].
// Hoje só existe o titular das finanças; um perfil novo (ex.: administrador) entra aqui.
public enum TipoUsuario
{
    Usuario = 1
}
