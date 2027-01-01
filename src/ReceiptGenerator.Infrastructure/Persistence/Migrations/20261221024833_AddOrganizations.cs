using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ReceiptGenerator.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrganizations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OrganizationId",
                table: "Users",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Organizations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LegalName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    TaxId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Phone = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LogoResource = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organizations", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_OrganizationId",
                table: "Users",
                column: "OrganizationId");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_Organizations_OrganizationId",
                table: "Users",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // O Supabase publica as tabelas do schema public na Data API. RLS sem políticas bloqueia esse acesso;
            // a API não é afetada porque conecta como dona das tabelas.
            migrationBuilder.Sql(@"ALTER TABLE ""Organizations"" ENABLE ROW LEVEL SECURITY;");

            // Cadastra a Coopertáxi (antes vinha da seção "Cooperative" do appsettings) e vincula a ela
            // todos os usuários existentes: para quem já usa, o recibo continua exatamente igual.
            migrationBuilder.Sql(@"
WITH coop AS (
    INSERT INTO ""Organizations"" (""Name"", ""LegalName"", ""TaxId"", ""Phone"", ""Email"", ""City"", ""LogoResource"")
    VALUES ('COOPERTÁXI JUNDIAÍ', 'Cooperativa de Trabalho dos Taxistas de Jundiaí - SP', '44.327.517/0001-65', '(11) 97474-9974', 'faleconosco@coopertaxijundiaisp.com.br', 'Jundiaí', 'coopertaxi-logo.png')
    RETURNING ""Id""
)
UPDATE ""Users"" SET ""OrganizationId"" = (SELECT ""Id"" FROM coop);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"UPDATE ""Users"" SET ""OrganizationId"" = NULL;");

            migrationBuilder.DropForeignKey(
                name: "FK_Users_Organizations_OrganizationId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "Organizations");

            migrationBuilder.DropIndex(
                name: "IX_Users_OrganizationId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                table: "Users");
        }
    }
}
