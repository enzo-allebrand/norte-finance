using App.Domain.Enums;

namespace App.Domain.Entities;

// Lançamento de receita ou despesa. Uma transferência entre contas são dois lançamentos (despesa na
// origem e receita no destino) com o mesmo TransferenciaId: são excluídos e editados juntos.
public class Transacao
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }
    public TipoTransacao Tipo { get; set; }
    public DateTime DataTransacao { get; set; }
    public Guid? TransferenciaId { get; set; }
    public int ContaId { get; set; }
    public Conta? Conta { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    // Gerado por um lançamento fixo (null = digitado pelo usuário).
    public int? LancamentoFixoId { get; set; }
    public LancamentoFixo? LancamentoFixo { get; set; }
    public DateTime DataCriacao { get; set; }

    // Compra parcelada no cartão: um lançamento por parcela, com o mesmo ParcelamentoId.
    public Guid? ParcelamentoId { get; set; }
    public int? Parcela { get; set; }
    public int? TotalParcelas { get; set; }

    // Identificador do banco (FITID do OFX): evita importar o mesmo movimento duas vezes.
    public string? IdentificadorBanco { get; set; }

    // Despesa registrada numa conta que guarda troco: o multiplicador da época, para refazer o troco se ela mudar.
    public int? TrocoMultiplicador { get; set; }

    // Nas duas pontas da transferência do troco: a despesa que o gerou.
    public int? TrocoDeId { get; set; }
    public Transacao? TrocoDe { get; set; }
}
