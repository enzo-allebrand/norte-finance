using App.Common;
using App.Domain.Enums;
using Xunit;

namespace App.Tests.Common;

public class CriptografiaTests
{
    [Fact]
    public void GeraHash_ComSaltAleatorio_ConfereSoComASenhaCerta()
    {
        var hash1 = Criptografia.GeraHash("minha-senha");
        var hash2 = Criptografia.GeraHash("minha-senha");

        Assert.NotEqual(hash1, hash2);
        Assert.StartsWith("pbkdf2-sha256$", hash1);
        Assert.True(Criptografia.VerificarHash("minha-senha", hash1, out var precisaAtualizar));
        Assert.False(precisaAtualizar);
        Assert.False(Criptografia.VerificarHash("outra-senha", hash1, out _));
    }

    [Theory]
    [InlineData("")]
    [InlineData("texto-qualquer")]
    [InlineData("pbkdf2-sha256$abc$xx$yy")]
    [InlineData("pbkdf2-sha256$1000$***$***")]
    public void VerificarHash_HashMalformado_DevolveFalso(string hash)
    {
        Assert.False(Criptografia.VerificarHash("senha", hash, out _));
    }
}

public class JsonLogTests
{
    [Fact]
    public void Serializar_MascaraCamposSigilosos()
    {
        var json = JsonLog.Serializar(new { Email = "a@b.com", Senha = "123456", Token = "abc" });

        Assert.Contains("a@b.com", json);
        Assert.DoesNotContain("123456", json);
        Assert.DoesNotContain("\"abc\"", json);
    }
}

public class TextoTests
{
    [Theory]
    [InlineData("enzo@email.com", true)]
    [InlineData("enzo.allebrand@sub.dominio.dev.br", true)]
    [InlineData("enzo@localhost", false)]
    [InlineData("Enzo <enzo@email.com>", false)]
    [InlineData("enzo@@email.com", false)]
    [InlineData(null, false)]
    public void EmailValido(string? email, bool esperado)
    {
        Assert.Equal(esperado, Texto.EmailValido(email));
    }
}

public class CodigoTipoTests
{
    [Theory]
    [InlineData(TipoCategoria.Ambos, TipoTransacao.Receita, true)]
    [InlineData(TipoCategoria.Ambos, TipoTransacao.Despesa, true)]
    [InlineData(TipoCategoria.Receita, TipoTransacao.Receita, true)]
    [InlineData(TipoCategoria.Receita, TipoTransacao.Despesa, false)]
    [InlineData(TipoCategoria.Despesa, TipoTransacao.Receita, false)]
    public void Categoria_AceitaSoANaturezaCompativel(TipoCategoria categoria, TipoTransacao transacao, bool esperado)
    {
        Assert.Equal(esperado, categoria.Aceita(transacao));
    }

    [Fact]
    public void Codigos_SaoOsMesmosDoBancoEDaApi()
    {
        Assert.Equal("R", TipoTransacao.Receita.ParaCodigo());
        Assert.Equal("A", TipoCategoria.Ambos.ParaCodigo());
        Assert.Equal(TipoTransacao.Despesa, CodigoTipo.ParaTipoTransacao(" d "));
        Assert.Null(CodigoTipo.ParaTipoTransacao("A"));
    }
}
