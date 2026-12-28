namespace App.Domain.DTO;

public class UsuarioAutenticadoDTO
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Ainda sem nenhuma conta: o front abre o cadastro guiado.
    public bool PrimeiroAcesso { get; set; }
}
