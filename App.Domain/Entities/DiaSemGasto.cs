namespace App.Domain.Entities;

// Marca "Não tive gastos" da agenda: só registra que o dia foi conferido, não cria lançamento.
// Despesa digitada depois no mesmo dia prevalece sobre a marca (ver AgendaService.DiasSemGastos).
public class DiaSemGasto
{
    public int Id { get; set; }
    public DateOnly Data { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime DataCriacao { get; set; }
}
