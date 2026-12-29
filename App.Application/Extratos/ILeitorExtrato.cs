using App.Domain.DTO;
using App.Domain.Enums;

namespace App.Application.Extratos;

// Estratégia de leitura do extrato de um banco. As classes são registradas na DI; a tela lista as que existirem.
public interface ILeitorExtrato
{
    BancoExtrato Banco { get; }
    string Nome { get; }

    // Como conseguir o arquivo e o que ele precisa ter (texto da tela).
    string Instrucao { get; }

    // Só interpreta o texto: categoria, repetidos e gravação ficam no ImportacaoService.
    ImportacaoAnaliseDTO Ler(string conteudo);
}
