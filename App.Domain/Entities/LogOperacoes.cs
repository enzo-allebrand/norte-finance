namespace App.Domain.Entities;

// Auditoria das operações (ILogService.InsereLog). Sem FK: o histórico não depende do cadastro.
public class LogOperacoes
{
    public int Id { get; set; }
    public DateTime DataHora { get; set; }
    public int? UsuarioId { get; set; }
    public int? UsuarioAlvoId { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public string? Ip { get; set; }
    public string? Antes { get; set; }
    public string? Depois { get; set; }
}
