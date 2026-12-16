using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class TarefaComSetor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "ProjectId",
                table: "ProjectFiles",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "ProjectId",
                table: "Activities",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "OrganizationId",
                table: "Activities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Sector",
                table: "Activities",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Ate aqui toda tarefa tinha projeto: o nucleo vem dele, e o setor fica Projetos (0).
            migrationBuilder.Sql(
                """
                UPDATE "Activities" AS a
                SET "OrganizationId" = p."OrganizationId"
                FROM "Projects" AS p
                WHERE p."Id" = a."ProjectId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Activities_OrganizationId",
                table: "Activities",
                column: "OrganizationId");

            migrationBuilder.AddForeignKey(
                name: "FK_Activities_Organizations_OrganizationId",
                table: "Activities",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Activities_Organizations_OrganizationId",
                table: "Activities");

            migrationBuilder.DropIndex(
                name: "IX_Activities_OrganizationId",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "Sector",
                table: "Activities");

            // Voltar exige projeto em toda tarefa: as tarefas so de setor (e os anexos delas) saem.
            migrationBuilder.Sql("""DELETE FROM "ProjectFiles" WHERE "ProjectId" IS NULL;""");
            migrationBuilder.Sql("""DELETE FROM "Activities" WHERE "ProjectId" IS NULL;""");

            migrationBuilder.AlterColumn<Guid>(
                name: "ProjectId",
                table: "ProjectFiles",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ProjectId",
                table: "Activities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
