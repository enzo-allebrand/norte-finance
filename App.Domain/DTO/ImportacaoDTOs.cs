using App.Common;

namespace App.Domain.DTO;

// Arquivo já lido como texto pelo navegador (que resolve a codificação).
public class AnalisarImportacaoRequestDTO
{
    public int? ContaId { get; set; }

    [NaoLogar]
    public string? Conteudo { get; set; }

    // Troca entradas por saídas: há banco que exporta com o sinal ao contrário.
    public bool Inverter { get; set; }
}

public class ImportacaoAnaliseDTO
{
    // "OFX" ou "CSV".
    public string Formato { get; set; } = string.Empty;
    public List<ImportacaoItemDTO> Itens { get; set; } = [];

    // Linhas sem data ou valor reconhecível.
    public int Ignoradas { get; set; }
}

public class ImportacaoItemDTO
{
    public DateOnly Data { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public decimal Valor { get; set; }

    // "R" ou "D".
    public string Tipo { get; set; } = string.Empty;
    public string? Identificador { get; set; }

    // Última categoria usada com a mesma descrição.
    public int? CategoriaId { get; set; }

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
