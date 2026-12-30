using App.Domain.Enums;

namespace App.Domain.Entities;

// Categoria escolhida sozinha na importação. Com Texto: vale para a descrição que contém o texto. Sem Texto: é a
// categoria padrão do TipoPadrao (uma de despesa e uma de receita), usada quando nada mais reconhece o lançamento.
public class RegraCategoria
{
    public int Id { get; set; }
    public string? Texto { get; set; }
    public TipoTransacao? TipoPadrao { get; set; }
    public int CategoriaId { get; set; }
    public Categoria? Categoria { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
}
