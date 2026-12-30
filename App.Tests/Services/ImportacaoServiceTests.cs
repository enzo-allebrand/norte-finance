using App.Application.Extratos;
using App.Application.Services;
using App.Domain.DTO;
using App.Domain.Entities;
using App.Domain.Enums;
using App.Domain.Exceptions;
using App.Domain.Interfaces.Application;
using App.Tests.Helpers;
using NSubstitute;
using Xunit;

namespace App.Tests.Services;

public class ImportacaoServiceTests
{
    private const string Ofx = """
        OFXHEADER:100
        <OFX><BANKTRANLIST>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20260305120000[-3:BRT]
        <TRNAMT>-45.90
        <FITID>A1
        <MEMO>PADARIA &amp; CIA
        </STMTTRN>
        <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20260306</DTPOSTED><TRNAMT>1200,00</TRNAMT><FITID>A2</FITID><NAME>SALARIO</NAME></STMTTRN>
        </BANKTRANLIST><LEDGERBAL><BALAMT>99</LEDGERBAL></OFX>
        """;

    private readonly Cenario _cenario = new();
    private readonly ImportacaoService _service;

    public ImportacaoServiceTests()
    {
        var log = Substitute.For<ILogService>();
        var transacoes = new TransacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, MockHelper.CriarUnitOfWork(), log);
        _service = new ImportacaoService(_cenario.Transacoes, _cenario.Contas, _cenario.Categorias, transacoes,
            new RegraCategoriaService(_cenario.Regras, _cenario.Categorias, transacoes, MockHelper.CriarUnitOfWork(), log),
            [new LeitorExtratoPadrao(), new LeitorExtratoPicPay()], MockHelper.CriarUnitOfWork(), log);
    }

    private ImportacaoAnaliseDTO Analisar(string conteudo, int conta = 10)
        => _service.Analisar(new AnalisarImportacaoRequestDTO { ContaId = conta, Conteudo = conteudo }, MockHelper.Auth());

    private const string PicPay = "Data,Hora,Tipo,Origem / Destino,Valor,Forma de pagamento\n"
        + "27/12/2026,10:32,Compra,Padaria do Zé,\"-R$ 18,50\",Saldo\n"
        + "27/12/2026,10:32,Troco guardado,Cofrinho,\"-0,50\",Saldo\n"
        + "26/12/2026,08:05:10,Pix enviado,Maria,\"- 1.200,00\",Saldo\n"
        + "25/12/2026,09:00,TED recebido,Empresa,\"3.000,00\",\n";

    private ImportacaoAnaliseDTO AnalisarPicPay(string conteudo = PicPay)
        => _service.Analisar(new AnalisarImportacaoRequestDTO { ContaId = 10, Banco = BancoExtrato.PicPay, Conteudo = conteudo }, MockHelper.Auth());

    [Fact]
    public void Analisar_PicPay_LeLayoutProprio()
    {
        var itens = AnalisarPicPay().Itens;

        Assert.Equal([("Padaria do Zé", "D", 18.50m), ("Troco guardado - Cofrinho", "D", 0.50m), ("Pix enviado - Maria", "D", 1200m), ("TED recebido - Empresa", "R", 3000m)],
            itens.Select(x => (x.Descricao, x.Tipo, x.Valor)));
        Assert.Equal((new DateOnly(2026, 12, 27), new TimeOnly(10, 32), "Compra · Saldo"), (itens[0].Data, itens[0].Hora!.Value, itens[0].Detalhe));
        Assert.Equal(4, itens.Select(x => x.Identificador).Distinct().Count());
    }

    [Fact]
    public void Analisar_PicPay_PontoEVirgulaESinalNaoInverteNoCartao()
    {
        _cenario.Corrente.Tipo = TipoConta.Cartao;

        var itens = AnalisarPicPay("DATA;HORA;TIPO;ORIGEM/DESTINO;VALOR;FORMA DE PAGAMENTO\n2026-12-27;10:32;Pix recebido;Ana;50,00;\n").Itens;

        Assert.Equal(("Pix recebido - Ana", "R", 50m), (itens[0].Descricao, itens[0].Tipo, itens[0].Valor));
    }

    [Fact]
    public void Importar_PicPayDuasVezes_NaoDuplicaEGravaAHora()
    {
        var itens = AnalisarPicPay().Itens;
        itens.ForEach(x => x.CategoriaId = x.Tipo == "R" ? 30 : 31);
        var pedido = new ConfirmarImportacaoRequestDTO { ContaId = 10, Itens = itens };

        Assert.Equal((4, 0), _service.Confirmar(pedido, MockHelper.Auth(), null));
        Assert.Equal(new DateTime(2026, 12, 27, 10, 32, 0), _cenario.Transacoes.Dados[0].DataTransacao);
        Assert.All(AnalisarPicPay().Itens, x => Assert.Equal("Já importado", x.Duplicado));
        Assert.Equal((0, 4), _service.Confirmar(pedido, MockHelper.Auth(), null));
    }

    [Theory]
    [InlineData(BancoExtrato.PicPay)]
    [InlineData((BancoExtrato)99)]
    public void Analisar_BancoErradoOuDesconhecido_LancaRegraNegocio(BancoExtrato banco)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Analisar(
            new AnalisarImportacaoRequestDTO { ContaId = 10, Banco = banco, Conteudo = "data;descricao;valor\n01/03/2026;Bar;-15,00\n" }, MockHelper.Auth()));
    }

    [Fact]
    public void ListarBancos_TemUmLeitorPorBancoEOGenericoPrimeiro()
    {
        var bancos = _service.ListarBancos().Select(x => x.Id).ToList();

        Assert.Equal(Enum.GetValues<BancoExtrato>().Order(), bancos.Order());
        Assert.Equal(BancoExtrato.Outro, bancos[0]);
    }

    [Theory]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("-R$ 10,00", -10)]
    [InlineData("10,5", 10.5)]
    [InlineData("1.234", 1234)]
    [InlineData("1.234.567", 1234567)]
    [InlineData("25,00 D", -25)]
    [InlineData("25,00-", -25)]
    [InlineData("150", 150)]
    public void LerValor_FormatosDeBanco(string texto, double esperado)
    {
        Assert.Equal((decimal)esperado, LeituraExtrato.LerValor(texto));
    }

    [Fact]
    public void Analisar_Ofx_LeSgmlEXml()
    {
        var analise = Analisar(Ofx);

        Assert.Equal("OFX", analise.Formato);
        Assert.Equal(("PADARIA & CIA", 45.90m, "D", "A1"),
            (analise.Itens[0].Descricao, analise.Itens[0].Valor, analise.Itens[0].Tipo, analise.Itens[0].Identificador));
        Assert.Equal(("SALARIO", 1200m, "R", new DateOnly(2026, 3, 6)),
            (analise.Itens[1].Descricao, analise.Itens[1].Valor, analise.Itens[1].Tipo, analise.Itens[1].Data));
    }

    [Fact]
    public void Analisar_CsvComPreambuloAspasESaldo()
    {
        var analise = Analisar("Extrato;Conta 123\n\nData;Histórico;Valor (R$);Saldo\n01/03/2026;\"Mercado; Centro\";-1.050,10;5\n02/03/2026;SALDO DO DIA;5,00;5\n03/03/2026;Pix;20,00;25\n");

        Assert.Equal(["Mercado; Centro", "Pix"], analise.Itens.Select(x => x.Descricao));
        Assert.Equal((1050.10m, "D"), (analise.Itens[0].Valor, analise.Itens[0].Tipo));
        Assert.Equal(1, analise.Ignoradas);
    }

    [Fact]
    public void Analisar_CsvComCreditoEDebitoSeparados()
    {
        var analise = Analisar("Data,Descrição,Crédito,Débito\n01/03/26,Luz,,\"100,00\"\n02/03/26,Venda,\"50,00\",\n");

        Assert.Equal([("D", 100m), ("R", 50m)], analise.Itens.Select(x => (x.Tipo, x.Valor)));
    }

    [Fact]
    public void Analisar_CsvDeCartao_CompraPositivaViraDespesa()
    {
        _cenario.Corrente.Tipo = TipoConta.Cartao;

        var analise = Analisar("date,title,amount\n2026-03-01,Loja,30.00\n2026-03-02,Bar,20.00\n2026-03-03,Pagamento recebido,-50.00\n");

        Assert.Equal(["D", "D", "R"], analise.Itens.Select(x => x.Tipo));
    }

    [Theory]
    [InlineData("")]
    [InlineData("qualquer texto sem colunas")]
    public void Analisar_ArquivoInvalido_LancaRegraNegocio(string conteudo)
    {
        Assert.Throws<RegraNegocioException>(() => Analisar(conteudo));
    }

    [Fact]
    public void Analisar_SugereCategoriaEMarcaUmDuplicadoPorLancamento()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 1, 9, 0, 0), "Padária");

        var analise = Analisar("data;descricao;valor\n01/03/2026;PADARIA;-15,00\n01/03/2026;PADARIA;-15,00\n");

        Assert.All(analise.Itens, x => Assert.Equal(31, x.CategoriaId));
        Assert.NotNull(analise.Itens[0].Duplicado);
        Assert.Null(analise.Itens[1].Duplicado);
    }

    [Fact]
    public void Analisar_MesmoValorEDia_PrefereAMesmaDescricaoEDizComQualParece()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 1), "Uber");
        _cenario.Lancar(2, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 1), "Padaria");

        var analise = Analisar("data;descricao;valor\n01/03/2026;Padaria;-15,00\n01/03/2026;Bar;-15,00\n");

        Assert.Equal(["Já está no extrato", "Parecido com \"Uber\""], analise.Itens.Select(x => x.Duplicado));
    }

    [Fact]
    public void Confirmar_MesmoArquivoDuasVezes_NaoDuplica()
    {
        ConfirmarImportacaoRequestDTO Pedido()
        {
            var itens = Analisar(Ofx).Itens;
            itens[0].CategoriaId = 31;
            itens[1].CategoriaId = 30;
            return new ConfirmarImportacaoRequestDTO { ContaId = 10, Itens = itens };
        }

        Assert.Equal((2, 0), _service.Confirmar(Pedido(), MockHelper.Auth(), null));
        Assert.All(Analisar(Ofx).Itens, x => Assert.Equal("Já importado", x.Duplicado));
        Assert.Equal((0, 2), _service.Confirmar(Pedido(), MockHelper.Auth(), null));
        Assert.Equal(2, _cenario.Transacoes.Dados.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(30)]
    [InlineData(40)]
    public void Confirmar_CategoriaAusenteDeOutroTipoOuDeOutroUsuario_LancaRegraNegocio(int? categoria)
    {
        Assert.Throws<RegraNegocioException>(() => _service.Confirmar(new ConfirmarImportacaoRequestDTO
        {
            ContaId = 10,
            Itens = [new ImportacaoItemDTO { Data = new DateOnly(2026, 3, 1), Descricao = "X", Valor = 1m, Tipo = "D", CategoriaId = categoria }]
        }, MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    private const string CsvInvertido = "data;descricao;valor\n01/03/2026;Uber;15,00\n";

    [Fact]
    public void Analisar_Invertido_ReconheceRepetidoDoTipoCerto()
    {
        _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 15m, new DateTime(2026, 3, 1), "Uber");

        Assert.Null(Analisar(CsvInvertido).Itens[0].Duplicado);
        var item = _service.Analisar(new AnalisarImportacaoRequestDTO { ContaId = 10, Conteudo = CsvInvertido, Inverter = true }, MockHelper.Auth()).Itens[0];
        Assert.Equal(("D", "Já está no extrato", 31), (item.Tipo, item.Duplicado, item.CategoriaId));
    }

    [Fact]
    public void Importar_BancoQueRepeteIdentificador_NaoPerdeMovimento()
    {
        var antigo = _cenario.Lancar(1, _cenario.Corrente, _cenario.Mercado, TipoTransacao.Despesa, 7m, new DateTime(2026, 2, 1), "Bar");
        antigo.IdentificadorBanco = "A1";

        var item = Analisar(Ofx).Itens[0];
        Assert.Null(item.Duplicado);
        item.CategoriaId = 31;
        Assert.Equal((1, 0), _service.Confirmar(new ConfirmarImportacaoRequestDTO { ContaId = 10, Itens = [item] }, MockHelper.Auth(), null));

        // Editado pelo usuário depois de importado: continua reconhecido.
        _cenario.Transacoes.Dados[^1].Valor = 50m;
        Assert.Equal("Já importado", Analisar(Ofx).Itens[0].Duplicado);
    }

    [Theory]
    [InlineData(12, "R", 10)]
    [InlineData(10, "D", 12)]
    public void Confirmar_PagamentoDeFatura_ViraTransferencia(int conta, string tipo, int outra)
    {
        _cenario.Contas.Dados.Add(new Conta { Id = 12, Descricao = "Cartão", Tipo = TipoConta.Cartao, DiaFechamento = 10, DiaVencimento = 17, UsuarioId = Cenario.Usuario });

        _service.Confirmar(Pagamento(conta, tipo, outra), MockHelper.Auth(), null);

        var par = _cenario.Transacoes.Dados;
        Assert.Equal([(10, TipoTransacao.Despesa), (12, TipoTransacao.Receita)], par.Select(x => (x.ContaId, x.Tipo)).Order());
        Assert.NotNull(par[0].TransferenciaId);
        Assert.Equal(par[0].TransferenciaId, par[1].TransferenciaId);
        Assert.All(par, x => Assert.Equal(_cenario.Transferencia.Id, x.CategoriaId));

        // O extrato do outro lado, com a data do banco um dia depois, é reconhecido.
        var analise = Analisar("data;descricao;valor\n01/03/2026;Loja;30,00\n01/03/2026;Bar;20,00\n02/03/2026;Pgto;-50,00\n", outra);
        Assert.Equal([null, null, "Parece uma transferência"], analise.Itens.Select(x => x.Duplicado));
    }

    [Theory]
    [InlineData(10, "R", 12)]
    [InlineData(10, "D", 11)]
    [InlineData(12, "D", 10)]
    [InlineData(12, "R", 20)]
    [InlineData(12, "R", 12)]
    public void Confirmar_PagamentoDeFaturaInvalido_LancaRegraNegocio(int conta, string tipo, int outra)
    {
        _cenario.Contas.Dados.Add(new Conta { Id = 12, Descricao = "Cartão", Tipo = TipoConta.Cartao, DiaFechamento = 10, DiaVencimento = 17, UsuarioId = Cenario.Usuario });

        Assert.Throws<RegraNegocioException>(() => _service.Confirmar(Pagamento(conta, tipo, outra), MockHelper.Auth(), null));
        Assert.Empty(_cenario.Transacoes.Dados);
    }

    private static ConfirmarImportacaoRequestDTO Pagamento(int conta, string tipo, int outra)
        => new()
        {
            ContaId = conta,
            Itens = [new ImportacaoItemDTO { Data = new DateOnly(2026, 3, 1), Descricao = "Pagamento", Valor = 50m, Tipo = tipo, TransferenciaContaId = outra }]
        };
}
