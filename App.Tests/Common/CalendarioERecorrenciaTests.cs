using App.Application.Services;
using App.Common;
using App.Domain.Enums;
using App.Domain.Exceptions;
using Xunit;

namespace App.Tests.Common;

public class CalendarioDiasUteisTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    public void Pascoa_DatasConhecidas(int ano, int mes, int dia)
    {
        Assert.Equal(new DateOnly(ano, mes, dia), CalendarioDiasUteis.Pascoa(ano));
    }

    [Theory]
    [InlineData("2026-01-01")] // Confraternização
    [InlineData("2026-02-16")] // Carnaval (segunda)
    [InlineData("2026-02-17")] // Carnaval (terça)
    [InlineData("2026-04-03")] // Sexta-feira Santa
    [InlineData("2026-06-04")] // Corpus Christi
    [InlineData("2026-11-20")] // Consciência Negra
    [InlineData("2026-12-25")]
    public void Feriados2026_NaoSaoDiasUteis(string data)
    {
        Assert.False(CalendarioDiasUteis.EhDiaUtil(DateOnly.Parse(data)));
    }

    [Fact]
    public void ConscienciaNegra_SoAPartirDe2024()
    {
        Assert.False(CalendarioDiasUteis.EhFeriado(new DateOnly(2023, 11, 20)));
        Assert.True(CalendarioDiasUteis.EhFeriado(new DateOnly(2024, 11, 20)));
    }

    [Theory]
    [InlineData(2026, 1, "2026-01-30")]  // 31/01 é sábado
    [InlineData(2026, 5, "2026-05-29")]  // 31/05 é domingo
    [InlineData(2026, 12, "2026-12-31")] // quinta-feira
    public void UltimoDiaUtilDoMes(int ano, int mes, string esperado)
    {
        Assert.Equal(DateOnly.Parse(esperado), CalendarioDiasUteis.UltimoDiaUtilDoMes(ano, mes));
    }

    [Theory]
    [InlineData(2026, 1, 5, "2026-01-08")]  // 01/01 feriado: 2, 5, 6, 7, 8
    [InlineData(2026, 2, 10, "2026-02-13")]
    [InlineData(2026, 2, 11, "2026-02-18")] // pula o Carnaval
    [InlineData(2026, 2, 22, "2026-02-27")] // mês com menos dias úteis: último
    public void DiaUtilDoMes(int ano, int mes, int n, string esperado)
    {
        Assert.Equal(DateOnly.Parse(esperado), CalendarioDiasUteis.DiaUtilDoMes(ano, mes, n));
    }
}

public class RecorrenciaTests
{
    [Fact]
    public void DiaDoMes31_EmFevereiroCaiNoUltimoDia()
    {
        var datas = Recorrencia.Ocorrencias(RegraRecorrencia.DiaDoMes, 31, new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 31)).ToList();

        Assert.Equal([new DateOnly(2026, 1, 31), new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 31)], datas);
    }

    [Fact]
    public void Semanal_TodaSexta()
    {
        var datas = Recorrencia.Ocorrencias(RegraRecorrencia.Semanal, 5, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)).ToList();

        Assert.Equal([4, 11, 18, 25], datas.Select(x => x.Day));
        Assert.All(datas, x => Assert.Equal(DayOfWeek.Friday, x.DayOfWeek));
    }

    [Fact]
    public void Ocorrencias_RespeitaOIntervalo()
    {
        var datas = Recorrencia.Ocorrencias(RegraRecorrencia.UltimoDiaUtil, 0, new DateOnly(2026, 1, 31), new DateOnly(2026, 3, 30)).ToList();

        // 30/01 fica antes do início e 31/03 depois do fim: só fevereiro.
        Assert.Equal([new DateOnly(2026, 2, 27)], datas);
    }

    [Theory]
    [InlineData(RegraRecorrencia.DiaDoMes, 10, "Todo dia 10 do mês")]
    [InlineData(RegraRecorrencia.DiaUtilDoMes, 5, "Todo 5º dia útil do mês")]
    [InlineData(RegraRecorrencia.UltimoDiaUtil, 0, "Todo último dia útil do mês")]
    [InlineData(RegraRecorrencia.Semanal, 1, "Toda segunda-feira")]
    [InlineData(RegraRecorrencia.Semanal, 6, "Todo sábado")]
    public void Descrever(RegraRecorrencia regra, int dia, string esperado)
    {
        Assert.Equal(esperado, Recorrencia.Descrever(regra, dia));
    }

    [Theory]
    [InlineData(RegraRecorrencia.DiaDoMes, 0)]
    [InlineData(RegraRecorrencia.DiaDoMes, 32)]
    [InlineData(RegraRecorrencia.DiaUtilDoMes, 23)]
    [InlineData(RegraRecorrencia.Semanal, 7)]
    [InlineData((RegraRecorrencia)99, 1)]
    public void Validar_DiaForaDaRegra_LancaRegraNegocio(RegraRecorrencia regra, int dia)
    {
        Assert.Throws<RegraNegocioException>(() => Recorrencia.Validar(regra, dia));
    }
}
