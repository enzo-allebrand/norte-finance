namespace App.Domain.Enums;

// Quando um lançamento fixo acontece. "Dia" (LancamentoFixo.Dia) depende da regra:
//  - DiaDoMes: dia 1–31 (mês mais curto: último dia do mês);
//  - DiaUtilDoMes: n-ésimo dia útil 1–22 (ex.: 5º dia útil);
//  - UltimoDiaUtil: sem "Dia";
//  - Semanal: dia da semana 0–6 (0 = domingo).
// Dia útil = segunda a sexta sem feriado nacional bancário (App.Common/CalendarioDiasUteis).
public enum RegraRecorrencia
{
    DiaDoMes = 1,
    DiaUtilDoMes = 2,
    UltimoDiaUtil = 3,
    Semanal = 4
}
