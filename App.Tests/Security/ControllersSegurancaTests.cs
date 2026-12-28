using System.Reflection;
using App.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace App.Tests.Security;

// Toda action exige login, exceto as de acesso (entrar e criar conta) e o tratamento de erro.
public class ControllersSegurancaTests
{
    private static readonly HashSet<string> AnonimasPermitidas =
    [
        "LoginController.Logar",
        "UsuarioController.Cadastrar",
        "UsuarioController.ConfirmarEmail",
        "UsuarioController.SolicitarRecuperacao",
        "UsuarioController.RedefinirSenha",
        "ErrorController.Handle"
    ];

    public static TheoryData<string> Actions()
    {
        var dados = new TheoryData<string>();
        foreach (var (controller, action) in ActionsDaApi())
        {
            dados.Add($"{controller.Name}.{action.Name}");
        }
        return dados;
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Action_ExigeAutenticacao_ExcetoAsDeAcesso(string nome)
    {
        var (controller, action) = ActionsDaApi().Single(x => $"{x.Controller.Name}.{x.Action.Name}" == nome);

        var anonima = action.IsDefined(typeof(AllowAnonymousAttribute)) || controller.IsDefined(typeof(AllowAnonymousAttribute));
        var autorizada = action.IsDefined(typeof(AuthorizeAttribute)) || controller.IsDefined(typeof(AuthorizeAttribute));

        if (AnonimasPermitidas.Contains(nome))
        {
            Assert.True(anonima, $"{nome} deveria ser anônima.");
        }
        else
        {
            Assert.False(anonima, $"{nome} não pode ser anônima.");
            Assert.True(autorizada, $"{nome} precisa de [Authorize].");
        }
    }

    private static IEnumerable<(Type Controller, MethodInfo Action)> ActionsDaApi()
        => typeof(NorteFinanceControllerBase).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(NonActionAttribute)))
                .Select(m => (t, m)));
}
