using App.Domain.Entities;
using App.Domain.Enums;

namespace App.Domain.Interfaces.Application;

public interface ICodigoVerificacaoService
{
    // Gera e envia um código novo. Pedido repetido em menos de 1 minuto não envia outro.
    Task Enviar(Usuario usuario, FinalidadeCodigo finalidade, CancellationToken cancellationToken);

    // Código certo é consumido; errado, vencido ou esgotado: RegraNegocioException.
    void Validar(int usuarioId, FinalidadeCodigo finalidade, string? codigo);
}
