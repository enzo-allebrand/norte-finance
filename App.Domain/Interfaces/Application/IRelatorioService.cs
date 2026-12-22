using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IRelatorioService
{
    // Totais, resumo por categoria e por mês e a lista de lançamentos dos filtros do extrato.
    RelatorioExtratoDTO Extrato(TransacaoFiltroDTO filtro, AuthData auth, string? ip);
}
