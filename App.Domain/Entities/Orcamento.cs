namespace App.Domain.Entities;

// Limite mensal de gastos de uma categoria (o mesmo todo mês).
public class Orcamento
{
    public int Id { get; set; }
    public decimal Valor { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
}
