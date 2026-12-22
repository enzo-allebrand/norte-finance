namespace App.Domain.DTO;

public class CategoriaRequestDTO
{
    public string? Descricao { get; set; }

    // "R", "D" ou "A". Vazio no cadastro = "A"; vazio na alteração = mantém o atual.
    public string? Tipo { get; set; }
}
