using App.Common;

namespace App.Domain.DTO;

public class ConfirmarEmailRequestDTO
{
    public string? Email { get; set; }

    [NaoLogar]
    public string? Codigo { get; set; }

    // A senha do cadastro: o código sozinho não confirma um cadastro refeito por outra pessoa.
    public string? Senha { get; set; }
    public bool ManterConectado { get; set; }
}

public class SolicitarRecuperacaoRequestDTO
{
    public string? Email { get; set; }
}

public class RedefinirSenhaRequestDTO
{
    public string? Email { get; set; }

    [NaoLogar]
    public string? Codigo { get; set; }
    public string? NovaSenha { get; set; }
}

public class AlterarSenhaRequestDTO
{
    public string? SenhaAtual { get; set; }
    public string? NovaSenha { get; set; }

    // Inscrição de notificações deste aparelho, a única mantida.
    [NaoLogar]
    public string? EndpointAtual { get; set; }
}

// Cadastro guiado do primeiro acesso: contas e categorias gravadas juntas.
public class PrimeiroAcessoRequestDTO
{
    public List<ContaRequestDTO>? Contas { get; set; }
    public List<CategoriaRequestDTO>? Categorias { get; set; }
}
