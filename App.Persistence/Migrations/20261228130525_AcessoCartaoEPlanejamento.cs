using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace App.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AcessoCartaoEPlanejamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transacao_ContaId",
                table: "Transacao");

            migrationBuilder.AddColumn<bool>(
                name: "EmailConfirmado",
                table: "Usuario",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Quem já tinha cadastro continua entrando sem precisar do código por e-mail.
            migrationBuilder.Sql("UPDATE \"Usuario\" SET \"EmailConfirmado\" = TRUE;");

            migrationBuilder.AddColumn<int>(
                name: "VersaoSessao",
                table: "Usuario",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "IdentificadorBanco",
                table: "Transacao",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Parcela",
                table: "Transacao",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParcelamentoId",
                table: "Transacao",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TotalParcelas",
                table: "Transacao",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiaFechamento",
                table: "Conta",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DiaVencimento",
                table: "Conta",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Limite",
                table: "Conta",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Tipo",
                table: "Conta",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateTable(
                name: "CodigoVerificacao",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    Finalidade = table.Column<int>(type: "integer", nullable: false),
                    CodigoHash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    EnviadoEm = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ExpiraEm = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Tentativas = table.Column<int>(type: "integer", nullable: false),
                    InicioJanela = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EnviosNaJanela = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CodigoVerificacao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CodigoVerificacao_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ContaPagar",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Descricao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Vencimento = table.Column<DateOnly>(type: "date", nullable: false),
                    Mensal = table.Column<bool>(type: "boolean", nullable: false),
                    DiaVencimento = table.Column<int>(type: "integer", nullable: false),
                    ProximaGerada = table.Column<bool>(type: "boolean", nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: false),
                    TransacaoId = table.Column<int>(type: "integer", nullable: true),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false),
                    DataCriacao = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContaPagar", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ContaPagar_Categoria_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "Categoria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ContaPagar_Transacao_TransacaoId",
                        column: x => x.TransacaoId,
                        principalTable: "Transacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ContaPagar_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Orcamento",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Valor = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    CategoriaId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Orcamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Orcamento_Categoria_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "Categoria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Orcamento_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transacao_ContaId_IdentificadorBanco",
                table: "Transacao",
                columns: new[] { "ContaId", "IdentificadorBanco" });

            migrationBuilder.CreateIndex(
                name: "IX_Transacao_ParcelamentoId",
                table: "Transacao",
                column: "ParcelamentoId");

            migrationBuilder.CreateIndex(
                name: "IX_CodigoVerificacao_UsuarioId_Finalidade",
                table: "CodigoVerificacao",
                columns: new[] { "UsuarioId", "Finalidade" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ContaPagar_CategoriaId",
                table: "ContaPagar",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_ContaPagar_TransacaoId",
                table: "ContaPagar",
                column: "TransacaoId");

            migrationBuilder.CreateIndex(
                name: "IX_ContaPagar_UsuarioId_Vencimento",
                table: "ContaPagar",
                columns: new[] { "UsuarioId", "Vencimento" });

            migrationBuilder.CreateIndex(
                name: "IX_Orcamento_CategoriaId",
                table: "Orcamento",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Orcamento_UsuarioId_CategoriaId",
                table: "Orcamento",
                columns: new[] { "UsuarioId", "CategoriaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CodigoVerificacao");

            migrationBuilder.DropTable(
                name: "ContaPagar");

            migrationBuilder.DropTable(
                name: "Orcamento");

            migrationBuilder.DropIndex(
                name: "IX_Transacao_ContaId_IdentificadorBanco",
                table: "Transacao");

            migrationBuilder.DropIndex(
                name: "IX_Transacao_ParcelamentoId",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "EmailConfirmado",
                table: "Usuario");

            migrationBuilder.DropColumn(
                name: "VersaoSessao",
                table: "Usuario");

            migrationBuilder.DropColumn(
                name: "IdentificadorBanco",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "Parcela",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "ParcelamentoId",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "TotalParcelas",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "DiaFechamento",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "DiaVencimento",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "Limite",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "Tipo",
                table: "Conta");

            migrationBuilder.CreateIndex(
                name: "IX_Transacao_ContaId",
                table: "Transacao",
                column: "ContaId");
        }
    }
}
