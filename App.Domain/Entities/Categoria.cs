using App.Domain.Enums;

namespace App.Domain.Entities;

public class Categoria
{
    public int Id { get; set; }
    public string Descricao { get; set; } = string.Empty;
    public TipoCategoria Tipo { get; set; } = TipoCategoria.Ambos;
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
}
