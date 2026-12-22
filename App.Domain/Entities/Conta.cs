namespace App.Domain.Entities;

// Conta do usuário (corrente, poupança, carteira...). O saldo atual não é gravado: é o saldo inicial
// mais as receitas menos as despesas lançadas nela (ContaService).
public class Conta
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal SaldoInicial { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime DataCriacao { get; set; }
}
