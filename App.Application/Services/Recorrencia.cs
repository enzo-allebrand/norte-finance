using App.Common;
using App.Domain.Enums;
using App.Domain.Exceptions;

namespace App.Application.Services;

// Datas de um lançamento fixo a partir da regra (RegraRecorrencia + Dia).
public static class Recorrencia
{
    private static readonly string[] DiasDaSemana =
        ["domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado"];

    // Regra e dia coerentes; senão RegraNegocioException com a mensagem para a tela.
    public static void Validar(RegraRecorrencia regra, int dia)
    {
        switch (regra)
        {
            case RegraRecorrencia.DiaDoMes when dia is < 1 or > 31:
                throw new RegraNegocioException("Informe um dia do mês entre 1 e 31.");
            case RegraRecorrencia.DiaUtilDoMes when dia is < 1 or > 22:
                throw new RegraNegocioException("Informe qual dia útil do mês, entre 1 e 22.");
            case RegraRecorrencia.Semanal when dia is < 0 or > 6:
                throw new RegraNegocioException("Informe o dia da semana.");
            case RegraRecorrencia.DiaDoMes or RegraRecorrencia.DiaUtilDoMes or RegraRecorrencia.UltimoDiaUtil or RegraRecorrencia.Semanal:
                return;
            default:
                throw new RegraNegocioException("Regra de repetição inválida.");
        }
    }

    public static string Descrever(RegraRecorrencia regra, int dia)
        => regra switch
        {
            RegraRecorrencia.DiaDoMes => $"Todo dia {dia} do mês",
            RegraRecorrencia.DiaUtilDoMes => $"Todo {dia}º dia útil do mês",
            RegraRecorrencia.UltimoDiaUtil => "Todo último dia útil do mês",
            RegraRecorrencia.Semanal => dia is 0 or 6 ? $"Todo {DiasDaSemana[dia]}" : $"Toda {DiasDaSemana[dia]}",
            _ => "Regra desconhecida"
        };

    // Ocorrências entre "de" e "ate" (inclusive), em ordem.
    public static IEnumerable<DateOnly> Ocorrencias(RegraRecorrencia regra, int dia, DateOnly de, DateOnly ate)
    {
        if (ate < de)
        {
            yield break;
        }

        if (regra == RegraRecorrencia.Semanal)
        {
            var primeira = de.AddDays(((int)(DayOfWeek)dia - (int)de.DayOfWeek + 7) % 7);
            for (var data = primeira; data <= ate; data = data.AddDays(7))
            {
                yield return data;
            }
            yield break;
        }

        for (var mes = new DateOnly(de.Year, de.Month, 1); mes <= ate; mes = mes.AddMonths(1))
        {
            var data = DataNoMes(regra, dia, mes.Year, mes.Month);
            if (data >= de && data <= ate)
            {
                yield return data;
            }
        }
    }

    // Próxima ocorrência a partir de "de" (inclusive), limitada a "fim" quando houver.
    public static DateOnly? Proxima(RegraRecorrencia regra, int dia, DateOnly de, DateOnly? fim)
    {
        var limite = fim ?? de.AddYears(2);
        foreach (var data in Ocorrencias(regra, dia, de, limite))
        {
            return data;
        }
        return null;
    }

    private static DateOnly DataNoMes(RegraRecorrencia regra, int dia, int ano, int mes)
        => regra switch
        {
            RegraRecorrencia.DiaDoMes => new DateOnly(ano, mes, Math.Min(dia, DateTime.DaysInMonth(ano, mes))),
            RegraRecorrencia.DiaUtilDoMes => CalendarioDiasUteis.DiaUtilDoMes(ano, mes, dia),
            RegraRecorrencia.UltimoDiaUtil => CalendarioDiasUteis.UltimoDiaUtilDoMes(ano, mes),
            _ => throw new ArgumentOutOfRangeException(nameof(regra))
        };
}
