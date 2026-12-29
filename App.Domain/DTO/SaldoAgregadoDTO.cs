using App.Domain.Enums;

namespace App.Domain.DTO;

// Soma dos lançamentos agrupada no banco por conta, tipo, se é transferência, se a data ainda não chegou
// (parcela do cartão) e se é anterior ao saldo informado na conta (não muda o saldo).
public record SaldoAgregadoDTO(int ContaId, TipoTransacao Tipo, bool Transferencia, decimal Total, bool Futuro = false,
    bool AntesDoSaldo = false);
