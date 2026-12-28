using App.Domain.Enums;

namespace App.Domain.Entities;

// Último código enviado por e-mail ao usuário, um por finalidade. Só o hash é gravado.
public class CodigoVerificacao
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public FinalidadeCodigo Finalidade { get; set; }

    // Vazio = código já usado ou não entregue.
    public string CodigoHash { get; set; } = string.Empty;
    public DateTime EnviadoEm { get; set; }
    public DateTime ExpiraEm { get; set; }
    public int Tentativas { get; set; }

    // Envios desde InicioJanela (limite por 24 horas).
    public DateTime InicioJanela { get; set; }
    public int EnviosNaJanela { get; set; }

    // xmin: duas tentativas ao mesmo tempo não contam como uma só.
    public uint Versao { get; set; }
}
