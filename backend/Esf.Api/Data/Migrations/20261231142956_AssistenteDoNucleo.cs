using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AssistenteDoNucleo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsServiceAccount",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AsAssistant",
                table: "OAuthAuthorizationCodes",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ConnectedByUserId",
                table: "AiAccessKeys",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AiAssistants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Guidelines = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GuidelinesUpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GuidelinesUpdatedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AiAssistants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AiAssistants_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AiAssistants_Users_GuidelinesUpdatedByUserId",
                        column: x => x.GuidelinesUpdatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AiAssistants_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AiAccessKeys_ConnectedByUserId",
                table: "AiAccessKeys",
                column: "ConnectedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AiAssistants_GuidelinesUpdatedByUserId",
                table: "AiAssistants",
                column: "GuidelinesUpdatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AiAssistants_OrganizationId",
                table: "AiAssistants",
                column: "OrganizationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AiAssistants_UserId",
                table: "AiAssistants",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_AiAccessKeys_Users_ConnectedByUserId",
                table: "AiAccessKeys",
                column: "ConnectedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AiAccessKeys_Users_ConnectedByUserId",
                table: "AiAccessKeys");

            migrationBuilder.DropTable(
                name: "AiAssistants");

            migrationBuilder.DropIndex(
                name: "IX_AiAccessKeys_ConnectedByUserId",
                table: "AiAccessKeys");

            migrationBuilder.DropColumn(
                name: "IsServiceAccount",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AsAssistant",
                table: "OAuthAuthorizationCodes");

            migrationBuilder.DropColumn(
                name: "ConnectedByUserId",
                table: "AiAccessKeys");
        }
    }
}
