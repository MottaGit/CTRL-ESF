using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class VisitaViraEtiqueta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Antes de apagar as colunas, cada visita vira uma tarefa com a etiqueta "Visita" do nucleo; o acompanhante
            // passa a seguir a tarefa (continua recebendo os avisos dela) e o turno e a hora vao para o comeco da
            // descricao ("Visita a tarde, 15:00.").
            migrationBuilder.Sql("""
                INSERT INTO "Tags" ("Id", "OrganizationId", "Name", "Color", "CreatedAt")
                SELECT gen_random_uuid(), o."OrganizationId", 'Visita', 'blue', now()
                FROM (SELECT DISTINCT "OrganizationId" FROM "Activities" WHERE "Kind" = 1) o
                ON CONFLICT ("OrganizationId", "Name") DO NOTHING;

                INSERT INTO "ActivityTags" ("ActivityId", "TagId")
                SELECT a."Id", t."Id"
                FROM "Activities" a
                JOIN "Tags" t ON t."OrganizationId" = a."OrganizationId" AND t."Name" = 'Visita'
                WHERE a."Kind" = 1
                ON CONFLICT DO NOTHING;

                INSERT INTO "ActivityFollowers" ("ActivityId", "VolunteerId", "CreatedAt")
                SELECT "Id", "CompanionVolunteerId", now()
                FROM "Activities"
                WHERE "Kind" = 1 AND "CompanionVolunteerId" IS NOT NULL
                ON CONFLICT DO NOTHING;

                UPDATE "Activities"
                SET "Description" = 'Visita '
                    || CASE "VisitShift" WHEN 0 THEN 'de manhã' WHEN 1 THEN 'à tarde' ELSE 'à noite' END
                    || COALESCE(', ' || "VisitTime", '') || '.'
                    || COALESCE(E'\n\n' || "Description", '')
                WHERE "Kind" = 1 AND "VisitShift" IS NOT NULL;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Activities_Volunteers_CompanionVolunteerId",
                table: "Activities");

            migrationBuilder.DropIndex(
                name: "IX_Activities_CompanionVolunteerId",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "CompanionVolunteerId",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "VisitShift",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "VisitTime",
                table: "Activities");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CompanionVolunteerId",
                table: "Activities",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Activities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "VisitShift",
                table: "Activities",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VisitTime",
                table: "Activities",
                type: "character varying(5)",
                maxLength: 5,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_CompanionVolunteerId",
                table: "Activities",
                column: "CompanionVolunteerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Activities_Volunteers_CompanionVolunteerId",
                table: "Activities",
                column: "CompanionVolunteerId",
                principalTable: "Volunteers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
