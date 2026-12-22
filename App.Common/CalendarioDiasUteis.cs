namespace App.Common;

// Dias úteis bancários no Brasil: segunda a sexta, fora os feriados nacionais e os dias em que os bancos não
// abrem (Carnaval segunda/terça e Corpus Christi). Feriados estaduais/municipais não entram.
// Usado pelos lançamentos fixos ("último dia útil do mês", "5º dia útil").
public static class CalendarioDiasUteis
{
    public static bool EhDiaUtil(DateOnly data)
        => data.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !EhFeriado(data);

    public static bool EhFeriado(DateOnly data)
        => Feriados(data.Year).Contains(data);

    // N-ésimo dia útil do mês (1 = primeiro). Se o mês não tiver tantos dias úteis, devolve o último.
    public static DateOnly DiaUtilDoMes(int ano, int mes, int n)
    {
        var data = new DateOnly(ano, mes, 1);
        var ultimo = data;
        var contador = 0;

        while (data.Month == mes)
        {
            if (EhDiaUtil(data))
            {
                ultimo = data;
                contador++;
                if (contador == n)
                {
                    return data;
                }
            }
            data = data.AddDays(1);
        }

        return ultimo;
    }

    public static DateOnly UltimoDiaUtilDoMes(int ano, int mes)
    {
        var data = new DateOnly(ano, mes, DateTime.DaysInMonth(ano, mes));
        while (!EhDiaUtil(data))
        {
            data = data.AddDays(-1);
        }
        return data;
    }

    public static IReadOnlySet<DateOnly> Feriados(int ano)
    {
        var pascoa = Pascoa(ano);

        var feriados = new HashSet<DateOnly>
        {
            new(ano, 1, 1),            // Confraternização Universal
            pascoa.AddDays(-48),       // Carnaval (segunda) — bancos fechados
            pascoa.AddDays(-47),       // Carnaval (terça) — bancos fechados
            pascoa.AddDays(-2),        // Sexta-feira Santa
            new(ano, 4, 21),           // Tiradentes
            new(ano, 5, 1),            // Dia do Trabalho
            pascoa.AddDays(60),        // Corpus Christi — bancos fechados
            new(ano, 9, 7),            // Independência
            new(ano, 10, 12),          // Nossa Senhora Aparecida
            new(ano, 11, 2),           // Finados
            new(ano, 11, 15),          // Proclamação da República
            new(ano, 12, 25)           // Natal
        };

        // Dia Nacional de Zumbi e da Consciência Negra: feriado nacional desde 2024 (Lei 14.759/2023).
        if (ano >= 2024)
        {
            feriados.Add(new DateOnly(ano, 11, 20));
        }

        return feriados;
    }

    // Domingo de Páscoa (algoritmo de Meeus/Jones/Butcher, calendário gregoriano).
    public static DateOnly Pascoa(int ano)
    {
        var a = ano % 19;
        var b = ano / 100;
        var c = ano % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var mes = (h + l - 7 * m + 114) / 31;
        var dia = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(ano, mes, dia);
    }
}
