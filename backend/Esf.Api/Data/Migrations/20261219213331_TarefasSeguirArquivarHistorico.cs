using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class TarefasSeguirArquivarHistorico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActivityId",
                table: "AuditEntries",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AssignedVolunteerId",
                table: "ActivityChecklistItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "DueDate",
                table: "ActivityChecklistItems",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedAt",
                table: "Activities",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                table: "Activities",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ActivityFollowers",
                columns: table => new
                {
                    ActivityId = table.Column<Guid>(type: "uuid", nullable: false),
                    VolunteerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActivityFollowers", x => new { x.ActivityId, x.VolunteerId });
                    table.ForeignKey(
                        name: "FK_ActivityFollowers_Activities_ActivityId",
                        column: x => x.ActivityId,
                        principalTable: "Activities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ActivityFollowers_Volunteers_VolunteerId",
                        column: x => x.VolunteerId,
                        principalTable: "Volunteers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProjectFollowers",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    VolunteerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectFollowers", x => new { x.ProjectId, x.VolunteerId });
                    table.ForeignKey(
                        name: "FK_ProjectFollowers_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProjectFollowers_Volunteers_VolunteerId",
                        column: x => x.VolunteerId,
                        principalTable: "Volunteers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_ActivityId",
                table: "AuditEntries",
                column: "ActivityId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityChecklistItems_AssignedVolunteerId",
                table: "ActivityChecklistItems",
                column: "AssignedVolunteerId");

            migrationBuilder.CreateIndex(
                name: "IX_ActivityFollowers_VolunteerId",
                table: "ActivityFollowers",
                column: "VolunteerId");

            migrationBuilder.CreateIndex(
                name: "IX_ProjectFollowers_VolunteerId",
                table: "ProjectFollowers",
                column: "VolunteerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ActivityChecklistItems_Volunteers_AssignedVolunteerId",
                table: "ActivityChecklistItems",
                column: "AssignedVolunteerId",
                principalTable: "Volunteers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // Historico que ja existia passa a aparecer na linha do tempo da tarefa: a propria tarefa, os itens do
            // checklist e os anexos que ainda existem (os excluidos ficam so no historico geral).
            migrationBuilder.Sql("""
                UPDATE "AuditEntries" SET "ActivityId" = "EntityId" WHERE "EntityType" = 'Tarefa';
                UPDATE "AuditEntries" e SET "ActivityId" = c."ActivityId"
                  FROM "ActivityChecklistItems" c WHERE e."EntityType" = 'Checklist' AND c."Id" = e."EntityId";
                UPDATE "AuditEntries" e SET "ActivityId" = c."ActivityId"
                  FROM "ActivityComments" c WHERE e."EntityType" = 'Comentário' AND c."Id" = e."EntityId";
                UPDATE "AuditEntries" e SET "ActivityId" = f."ActivityId"
                  FROM "ProjectFiles" f WHERE e."EntityType" = 'Arquivo' AND f."Id" = e."EntityId" AND f."ActivityId" IS NOT NULL;
                """);

            // "Criada por" das tarefas antigas: quem aparece criando no historico.
            migrationBuilder.Sql("""
                UPDATE "Activities" a SET "CreatedByUserId" = e."UserId"
                  FROM "AuditEntries" e
                 WHERE e."EntityType" = 'Tarefa' AND e."Action" = 0 AND e."EntityId" = a."Id" AND e."UserId" IS NOT NULL;
                """);

            // Seguidores iniciais: o responsavel de cada projeto segue o projeto e quem ja comentou segue a tarefa.
            migrationBuilder.Sql("""
                INSERT INTO "ProjectFollowers" ("ProjectId", "VolunteerId", "CreatedAt")
                SELECT p."Id", p."OwnerVolunteerId", now() FROM "Projects" p WHERE p."OwnerVolunteerId" IS NOT NULL
                ON CONFLICT DO NOTHING;
                INSERT INTO "ActivityFollowers" ("ActivityId", "VolunteerId", "CreatedAt")
                SELECT DISTINCT c."ActivityId", u."VolunteerId", now()
                  FROM "ActivityComments" c JOIN "Users" u ON u."Id" = c."AuthorUserId"
                 WHERE u."VolunteerId" IS NOT NULL
                ON CONFLICT DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActivityChecklistItems_Volunteers_AssignedVolunteerId",
                table: "ActivityChecklistItems");

            migrationBuilder.DropTable(
                name: "ActivityFollowers");

            migrationBuilder.DropTable(
                name: "ProjectFollowers");

            migrationBuilder.DropIndex(
                name: "IX_AuditEntries_ActivityId",
                table: "AuditEntries");

            migrationBuilder.DropIndex(
                name: "IX_ActivityChecklistItems_AssignedVolunteerId",
                table: "ActivityChecklistItems");

            migrationBuilder.DropColumn(
                name: "ActivityId",
                table: "AuditEntries");

            migrationBuilder.DropColumn(
                name: "AssignedVolunteerId",
                table: "ActivityChecklistItems");

            migrationBuilder.DropColumn(
                name: "DueDate",
                table: "ActivityChecklistItems");

            migrationBuilder.DropColumn(
                name: "ArchivedAt",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "Activities");
        }
    }
}
