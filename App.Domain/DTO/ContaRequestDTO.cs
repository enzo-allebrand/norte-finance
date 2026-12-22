namespace App.Domain.DTO;

public class ContaRequestDTO
{
    public string? Descricao { get; set; }

    // Vazio no cadastro = 0; vazio na alteração = mantém o atual.
    public decimal? SaldoInicial { get; set; }
}
