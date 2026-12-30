namespace App.Domain.Entities;

// Taxa diária do CDI publicada pelo Banco Central (% ao dia). Igual para todos os usuários.
public class TaxaCdi
{
    public int Id { get; set; }
    public DateOnly Data { get; set; }
    public decimal Valor { get; set; }
}
