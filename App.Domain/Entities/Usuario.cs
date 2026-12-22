namespace App.Domain.Entities;

// Titular das finanças. O e-mail (sempre em minúsculas) é o login e é único.
public class Usuario
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string SenhaHash { get; set; } = string.Empty;
    public DateTime DataCriacao { get; set; }
}
