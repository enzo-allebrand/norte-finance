using App.Domain.Enums;

namespace App.Domain.Entities;

// Lançamento que se repete (salário, aluguel, assinatura...). O LancamentoFixoWorker gera os lançamentos
// (Transacao.LancamentoFixoId) de cada ocorrência até hoje; UltimaOcorrencia guarda a última data já gerada,
// então lançamento gerado e depois excluído pelo usuário não volta.
public class LancamentoFixo
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public TipoTransacao Tipo { get; set; }
    public int ContaId { get; set; }
    public Conta? Conta { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public RegraRecorrencia Regra { get; set; }
    public int Dia { get; set; }
    public DateOnly DataInicio { get; set; }
    public DateOnly? DataFim { get; set; }
    public DateOnly? UltimaOcorrencia { get; set; }
    public bool Ativo { get; set; } = true;
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public DateTime DataCriacao { get; set; }

    // Controle de concorrência (xmin do PostgreSQL): a rotina e o usuário podem gravar o mesmo fixo ao mesmo
    // tempo; quem gravar com a versão antiga recebe DbUpdateConcurrencyException em vez de sobrescrever.
    public uint Versao { get; set; }
}
