using App.Common;
using App.Domain.Enums;

namespace App.Domain.DTO;

// Banco que a importação sabe ler (opção da tela).
public class BancoExtratoDTO
{
    public BancoExtrato Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Instrucao { get; set; } = string.Empty;
}

// Arquivo já lido como texto pelo navegador (que resolve a codificação).
public class AnalisarImportacaoRequestDTO
{
    public int? ContaId { get; set; }
    public BancoExtrato Banco { get; set; } = BancoExtrato.Outro;

    [NaoLogar]
    public string? Conteudo { get; set; }

    // Troca entradas por saídas: há banco que exporta com o sinal ao contrário.
    public bool Inverter { get; set; }
}

public class ImportacaoAnaliseDTO
{
    // "OFX", "CSV" ou o nome do banco com layout próprio.
    public string Formato { get; set; } = string.Empty;
    public List<ImportacaoItemDTO> Itens { get; set; } = [];

    // Linhas sem data ou valor reconhecível.
    public int Ignoradas { get; set; }
}

public class ImportacaoItemDTO
{
    public DateOnly Data { get; set; }

    // Só alguns bancos informam; sem hora, grava meio-dia.
    public TimeOnly? Hora { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public string? Identificador { get; set; }

    // O que mais o banco informa (tipo do movimento, forma de pagamento). Só para a conferência: não é gravado.
    public string? Detalhe { get; set; }

    // Vem de uma regra, da última usada com a mesma descrição ou da categoria padrão (CategoriaPadrao).
    public int? CategoriaId { get; set; }
    public bool CategoriaPadrao { get; set; }

    // Pagamento de fatura, no lugar da categoria: a outra ponta (a conta que pagou ou o cartão pago).
    public int? TransferenciaContaId { get; set; }

    // Já existe no extrato um lançamento que parece ser o mesmo (texto para a tela).
    public string? Duplicado { get; set; }
}

public class ConfirmarImportacaoRequestDTO
{
    public int? ContaId { get; set; }

    [NaoLogar]
    public List<ImportacaoItemDTO>? Itens { get; set; }
}
