using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface ILancamentoFixoService
{
    List<LancamentoFixoDTO> Listar(AuthData auth);

    // Incluir/Alterar já lançam as ocorrências vencidas até hoje.
    LancamentoFixoDTO Incluir(LancamentoFixoRequestDTO request, AuthData auth, string? ip);
    LancamentoFixoDTO Alterar(int id, LancamentoFixoRequestDTO request, AuthData auth, string? ip);
    LancamentoFixoDTO AlterarStatus(int id, bool ativo, AuthData auth, string? ip);

    // Os lançamentos já gerados ficam no extrato (sem o vínculo com o fixo).
    void Excluir(int id, AuthData auth, string? ip);

    SimulacaoRecorrenciaDTO Simular(int regra, int dia, DateOnly? dataInicio, int quantidade);

    // Rotina (LancamentoFixoWorker): gera as ocorrências até "hoje" de todos os fixos ativos. Devolve quantos
    // lançamentos criou. Falha em um fixo vai para o LogErro e não impede os outros.
    int GerarPendentes(DateOnly hoje);
}
