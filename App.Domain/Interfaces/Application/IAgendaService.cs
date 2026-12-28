using App.Domain.DTO;
using App.Domain.DTO.Auth;

namespace App.Domain.Interfaces.Application;

public interface IAgendaService
{
    AgendaMesDTO Mes(int ano, int mes, AuthData auth);

    // "Não tive gastos": marca o dia como conferido, sem criar lançamento.
    void MarcarSemGastos(DateOnly? data, AuthData auth, string? ip);
    void DesmarcarSemGastos(DateOnly data, AuthData auth, string? ip);

    // Dias marcados que continuam sem despesa digitada (datas opcionais, inclusive). Também usado no relatório.
    List<DateOnly> DiasSemGastos(DateOnly? inicio, DateOnly? fim, AuthData auth);
}
