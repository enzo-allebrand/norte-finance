using App.Domain.Enums;

namespace App.Domain.DTO;

// Soma dos lançamentos agrupada no banco por conta, tipo e se é transferência.
public record SaldoAgregadoDTO(int ContaId, TipoTransacao Tipo, bool Transferencia, decimal Total);
