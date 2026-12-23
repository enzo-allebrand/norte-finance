using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Persistence.Migrations
{
    // LancamentoFixo.Versao = coluna de sistema xmin. O Npgsql não gera DDL para ela (o script desta migration
    // só registra o histórico); fica aqui para o snapshot do modelo conhecer o controle de concorrência.
    /// <inheritdoc />
    public partial class VersaoLancamentoFixo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "LancamentoFixo",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "xmin",
                table: "LancamentoFixo");
        }
    }
}
