using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class SetoresDoNucleo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SectorId",
                table: "Volunteers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SectorId",
                table: "Activities",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Sectors",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sectors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sectors_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Cada nucleo ganha os sete setores de antes (agora editaveis) e o setor de cada voluntario e de cada tarefa
            // passa a apontar para o do nucleo dele. A tarefa de projeto do setor Projetos (o caso comum, que nem mostrava
            // o setor) fica sem setor.
            migrationBuilder.Sql("""
                INSERT INTO "Sectors" ("Id", "OrganizationId", "Name", "Color", "CreatedAt")
                SELECT gen_random_uuid(), o."Id", s.name, s.color, now()
                FROM "Organizations" o
                CROSS JOIN (VALUES ('Projetos', 'teal'), ('Jurídico', 'purple'), ('Pessoas', 'pink'), ('Comunicação', 'orange'),
                                   ('Qualidade', 'green'), ('Financeiro', 'amber'), ('Gestão', 'blue')) AS s(name, color);

                UPDATE "Volunteers" v SET "SectorId" = s."Id"
                FROM "Sectors" s
                WHERE s."OrganizationId" = v."OrganizationId"
                  AND s."Name" = (ARRAY['Projetos', 'Jurídico', 'Pessoas', 'Comunicação', 'Qualidade', 'Financeiro', 'Gestão'])[v."Sector" + 1];

                UPDATE "Activities" a SET "SectorId" = s."Id"
                FROM "Sectors" s
                WHERE s."OrganizationId" = a."OrganizationId"
                  AND NOT (a."ProjectId" IS NOT NULL AND a."Sector" = 0)
                  AND s."Name" = (ARRAY['Projetos', 'Jurídico', 'Pessoas', 'Comunicação', 'Qualidade', 'Financeiro', 'Gestão'])[a."Sector" + 1];
                """);

            migrationBuilder.DropIndex(
                name: "IX_Volunteers_Sector",
                table: "Volunteers");

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "Volunteers");

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "Activities");

            migrationBuilder.CreateIndex(
                name: "IX_Volunteers_SectorId",
                table: "Volunteers",
                column: "SectorId");

            migrationBuilder.CreateIndex(
                name: "IX_Activities_SectorId",
                table: "Activities",
                column: "SectorId");

            migrationBuilder.CreateIndex(
                name: "IX_Sectors_OrganizationId_Name",
                table: "Sectors",
                columns: new[] { "OrganizationId", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Activities_Sectors_SectorId",
                table: "Activities",
                column: "SectorId",
                principalTable: "Sectors",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Volunteers_Sectors_SectorId",
                table: "Volunteers",
                column: "SectorId",
                principalTable: "Sectors",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Activities_Sectors_SectorId",
                table: "Activities");

            migrationBuilder.DropForeignKey(
                name: "FK_Volunteers_Sectors_SectorId",
                table: "Volunteers");

            migrationBuilder.DropTable(
                name: "Sectors");

            migrationBuilder.DropIndex(
                name: "IX_Volunteers_SectorId",
                table: "Volunteers");

            migrationBuilder.DropIndex(
                name: "IX_Activities_SectorId",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "SectorId",
                table: "Volunteers");

            migrationBuilder.DropColumn(
                name: "SectorId",
                table: "Activities");

            migrationBuilder.AddColumn<int>(
                name: "Sector",
                table: "Volunteers",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Sector",
                table: "Activities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_Volunteers_Sector",
                table: "Volunteers",
                column: "Sector");
        }
    }
}
