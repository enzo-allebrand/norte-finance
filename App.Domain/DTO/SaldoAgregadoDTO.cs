using App.Domain.Enums;

namespace App.Domain.DTO;

// Soma dos lançamentos agrupada no banco por conta, tipo, se é transferência e se a data ainda não chegou
// (parcela do cartão).
public record SaldoAgregadoDTO(int ContaId, TipoTransacao Tipo, bool Transferencia, decimal Total, bool Futuro = false);
