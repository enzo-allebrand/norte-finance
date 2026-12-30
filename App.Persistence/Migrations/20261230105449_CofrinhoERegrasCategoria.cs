using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace App.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CofrinhoERegrasCategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "TrocoDeId",
                table: "Transacao",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrocoMultiplicador",
                table: "Transacao",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PercentualCdi",
                table: "Conta",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "RendimentoAte",
                table: "Conta",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RendimentoPendente",
                table: "Conta",
                type: "numeric(18,10)",
                precision: 18,
                scale: 10,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "TrocoContaId",
                table: "Conta",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrocoMultiplicador",
                table: "Conta",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RegraCategoria",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Texto = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    TipoPadrao = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: true),
                    CategoriaId = table.Column<int>(type: "integer", nullable: false),
                    UsuarioId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegraCategoria", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RegraCategoria_Categoria_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "Categoria",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RegraCategoria_Usuario_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuario",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TaxaCdi",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(12,8)", precision: 12, scale: 8, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxaCdi", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transacao_TrocoDeId",
                table: "Transacao",
                column: "TrocoDeId");

            migrationBuilder.CreateIndex(
                name: "IX_Conta_TrocoContaId",
                table: "Conta",
                column: "TrocoContaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegraCategoria_CategoriaId",
                table: "RegraCategoria",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_RegraCategoria_UsuarioId",
                table: "RegraCategoria",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_TaxaCdi_Data",
                table: "TaxaCdi",
                column: "Data",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Conta_Conta_TrocoContaId",
                table: "Conta",
                column: "TrocoContaId",
                principalTable: "Conta",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Transacao_Transacao_TrocoDeId",
                table: "Transacao",
                column: "TrocoDeId",
                principalTable: "Transacao",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Conta_Conta_TrocoContaId",
                table: "Conta");

            migrationBuilder.DropForeignKey(
                name: "FK_Transacao_Transacao_TrocoDeId",
                table: "Transacao");

            migrationBuilder.DropTable(
                name: "RegraCategoria");

            migrationBuilder.DropTable(
                name: "TaxaCdi");

            migrationBuilder.DropIndex(
                name: "IX_Transacao_TrocoDeId",
                table: "Transacao");

            migrationBuilder.DropIndex(
                name: "IX_Conta_TrocoContaId",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "TrocoDeId",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "TrocoMultiplicador",
                table: "Transacao");

            migrationBuilder.DropColumn(
                name: "PercentualCdi",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "RendimentoAte",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "RendimentoPendente",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "TrocoContaId",
                table: "Conta");

            migrationBuilder.DropColumn(
                name: "TrocoMultiplicador",
                table: "Conta");
        }
    }
}
