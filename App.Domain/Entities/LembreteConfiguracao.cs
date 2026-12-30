namespace App.Domain.Entities;

// Lembrete diário de registrar os gastos (uma linha por usuário). UltimoEnvio é o último dia já processado
// pelo LembreteWorker: garante no máximo um lembrete por dia, mesmo reiniciando a API.
public class LembreteConfiguracao
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public bool Ativo { get; set; }

    // Horário de Brasília.
    public TimeOnly Horario { get; set; }
    public DateOnly? UltimoEnvio { get; set; }

    // false = não lembra no dia que já tem lançamento registrado ou a marca "Não tive gastos".
    public bool LembrarSempre { get; set; } = true;

    // Controle de concorrência (xmin): a rotina e o usuário podem gravar ao mesmo tempo.
    public uint Versao { get; set; }
}
