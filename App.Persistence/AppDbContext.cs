using App.Domain.Entities;
using App.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace App.Persistence;

public class AppDbContext : DbContext
{
    // DateTime sem fuso (horário de Brasília, como o usuário digitou) em "timestamp without time zone".
    static AppDbContext()
    {
        AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
    }

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuario { get; set; }
    public DbSet<Conta> Conta { get; set; }
    public DbSet<Categoria> Categoria { get; set; }
    public DbSet<Transacao> Transacao { get; set; }
    public DbSet<LancamentoFixo> LancamentoFixo { get; set; }
    public DbSet<DiaSemGasto> DiaSemGasto { get; set; }
    public DbSet<LembreteConfiguracao> LembreteConfiguracao { get; set; }
    public DbSet<InscricaoPush> InscricaoPush { get; set; }
    public DbSet<CodigoVerificacao> CodigoVerificacao { get; set; }
    public DbSet<ContaPagar> ContaPagar { get; set; }
    public DbSet<Orcamento> Orcamento { get; set; }
    public DbSet<RegraCategoria> RegraCategoria { get; set; }
    public DbSet<TaxaCdi> TaxaCdi { get; set; }
    public DbSet<LogErro> LogErro { get; set; }
    public DbSet<LogOperacoes> LogOperacoes { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.Property(x => x.Nome).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(180).IsRequired();
            entity.Property(x => x.SenhaHash).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Versao).IsRowVersion();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Conta>(entity =>
        {
            entity.Property(x => x.Descricao).HasMaxLength(150).IsRequired();
            entity.Property(x => x.SaldoInicial).HasPrecision(12, 2);
            entity.Property(x => x.Limite).HasPrecision(12, 2);
            entity.Property(x => x.PercentualCdi).HasPrecision(6, 2);
            entity.Property(x => x.RendimentoPendente).HasPrecision(18, 10);
            // Uma conta guarda troco em um cofrinho só.
            entity.HasIndex(x => x.TrocoContaId).IsUnique();
            entity.HasOne(x => x.TrocoConta).WithMany().HasForeignKey(x => x.TrocoContaId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(x => x.Tipo).HasConversion<int>();
            entity.HasIndex(x => x.UsuarioId);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Categoria>(entity =>
        {
            entity.Property(x => x.Descricao).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Tipo).HasConversion(CodigoCategoria()).HasMaxLength(1).IsRequired();
            entity.HasIndex(x => x.UsuarioId);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        // Conta e categoria com lançamentos não são excluídas (o service avisa; a FK garante).
        modelBuilder.Entity<Transacao>(entity =>
        {
            entity.Property(x => x.Descricao).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Valor).HasPrecision(12, 2);
            entity.Property(x => x.Tipo).HasConversion(CodigoTransacao()).HasMaxLength(1).IsRequired();
            entity.HasIndex(x => new { x.UsuarioId, x.DataTransacao });
            entity.HasIndex(x => x.CategoriaId);
            entity.HasIndex(x => x.TransferenciaId);
            entity.HasIndex(x => x.ParcelamentoId);
            // Sem unicidade: há banco que repete o identificador em movimentos diferentes.
            entity.Property(x => x.IdentificadorBanco).HasMaxLength(100);
            entity.HasIndex(x => new { x.ContaId, x.IdentificadorBanco });
            entity.HasOne(x => x.Conta).WithMany().HasForeignKey(x => x.ContaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);

            // Excluir o fixo mantém os lançamentos já gerados. O índice único impede gerar a mesma
            // ocorrência duas vezes (NULL não conflita: lançamentos manuais ficam livres).
            entity.HasOne(x => x.LancamentoFixo).WithMany().HasForeignKey(x => x.LancamentoFixoId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.LancamentoFixoId, x.DataTransacao }).IsUnique();
            entity.HasOne(x => x.TrocoDe).WithMany().HasForeignKey(x => x.TrocoDeId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LancamentoFixo>(entity =>
        {
            entity.Property(x => x.Descricao).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Valor).HasPrecision(12, 2);
            entity.Property(x => x.Tipo).HasConversion(CodigoTransacao()).HasMaxLength(1).IsRequired();
            entity.Property(x => x.Regra).HasConversion<int>();
            // uint + IsRowVersion = coluna de sistema xmin (não cria coluna).
            entity.Property(x => x.Versao).IsRowVersion();
            entity.HasIndex(x => x.UsuarioId);
            entity.HasIndex(x => x.Ativo);
            entity.HasOne(x => x.Conta).WithMany().HasForeignKey(x => x.ContaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DiaSemGasto>(entity =>
        {
            entity.HasIndex(x => new { x.UsuarioId, x.Data }).IsUnique();
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LembreteConfiguracao>(entity =>
        {
            entity.Property(x => x.Versao).IsRowVersion();
            entity.HasIndex(x => x.UsuarioId).IsUnique();
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InscricaoPush>(entity =>
        {
            entity.Property(x => x.Endpoint).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.P256dh).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Auth).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.Endpoint).IsUnique();
            entity.HasIndex(x => x.UsuarioId);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CodigoVerificacao>(entity =>
        {
            entity.Property(x => x.CodigoHash).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Finalidade).HasConversion<int>();
            entity.Property(x => x.Versao).IsRowVersion();
            entity.HasIndex(x => new { x.UsuarioId, x.Finalidade }).IsUnique();
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContaPagar>(entity =>
        {
            entity.Property(x => x.Descricao).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Valor).HasPrecision(12, 2);
            entity.Property(x => x.Versao).IsRowVersion();
            entity.HasIndex(x => new { x.UsuarioId, x.Vencimento });
            // Excluir o lançamento devolve a conta para pendente.
            entity.HasOne(x => x.Transacao).WithMany().HasForeignKey(x => x.TransacaoId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Orcamento>(entity =>
        {
            entity.Property(x => x.Valor).HasPrecision(12, 2);
            entity.HasIndex(x => new { x.UsuarioId, x.CategoriaId }).IsUnique();
            // O limite não faz sentido sem a categoria: sai junto com ela.
            entity.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RegraCategoria>(entity =>
        {
            entity.Property(x => x.Texto).HasMaxLength(100);
            entity.Property(x => x.TipoPadrao).HasConversion(CodigoTransacao()).HasMaxLength(1);
            entity.HasIndex(x => x.UsuarioId);
            // A regra não faz sentido sem a categoria: sai junto com ela.
            entity.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TaxaCdi>(entity =>
        {
            entity.Property(x => x.Valor).HasPrecision(12, 8);
            entity.HasIndex(x => x.Data).IsUnique();
        });

        modelBuilder.Entity<LogErro>(entity =>
        {
            entity.HasIndex(x => x.Codigo).IsUnique();
            entity.HasIndex(x => x.DataHora);
            entity.Property(x => x.Codigo).HasMaxLength(12).IsRequired();
            entity.Property(x => x.Ip).HasMaxLength(64);
            entity.Property(x => x.Metodo).HasMaxLength(10);
            entity.Property(x => x.Rota).HasMaxLength(300);
            entity.Property(x => x.TipoExcecao).HasMaxLength(300).IsRequired();
            entity.Property(x => x.Mensagem).IsRequired();
        });

        modelBuilder.Entity<LogOperacoes>(entity =>
        {
            entity.HasIndex(x => x.DataHora);
            entity.HasIndex(x => x.UsuarioId);
            entity.Property(x => x.Descricao).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Ip).HasMaxLength(64);
        });

        base.OnModelCreating(modelBuilder);
    }

    // Enums gravados como o código de uma letra ("R", "D", "A"), legível direto no banco.
    private static Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TipoTransacao, string> CodigoTransacao()
        => new(v => ((char)v).ToString(), v => (TipoTransacao)v[0]);

    private static Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<TipoCategoria, string> CodigoCategoria()
        => new(v => ((char)v).ToString(), v => (TipoCategoria)v[0]);
}
