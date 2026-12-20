using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Esf.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CandidaturasDeVoluntarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanRecruit",
                table: "Users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ApplicationsOpen",
                table: "Organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ApplicationsToken",
                table: "Organizations",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "VolunteerApplications",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Stage = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StageChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Email = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Instagram = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    HomeDistrict = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    HomeCity = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    AvailabilityMask = table.Column<int>(type: "integer", nullable: false),
                    AnswersJson = table.Column<string>(type: "text", nullable: false),
                    FitProjetos = table.Column<int>(type: "integer", nullable: false),
                    FitPessoas = table.Column<int>(type: "integer", nullable: false),
                    FitComunicacao = table.Column<int>(type: "integer", nullable: false),
                    FitAdministrativo = table.Column<int>(type: "integer", nullable: false),
                    PrivacyVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InterviewAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InterviewPlace = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    MessageToCandidate = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    VolunteerId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnonymizedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VolunteerApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VolunteerApplications_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VolunteerApplications_Volunteers_VolunteerId",
                        column: x => x.VolunteerId,
                        principalTable: "Volunteers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "VolunteerApplicationEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    At = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ByName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VolunteerApplicationEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VolunteerApplicationEvents_VolunteerApplications_Applicatio~",
                        column: x => x.ApplicationId,
                        principalTable: "VolunteerApplications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Organizations_ApplicationsToken",
                table: "Organizations",
                column: "ApplicationsToken",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerApplicationEvents_ApplicationId",
                table: "VolunteerApplicationEvents",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerApplications_Code",
                table: "VolunteerApplications",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerApplications_OrganizationId_Stage",
                table: "VolunteerApplications",
                columns: new[] { "OrganizationId", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerApplications_TokenHash",
                table: "VolunteerApplications",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VolunteerApplications_VolunteerId",
                table: "VolunteerApplications",
                column: "VolunteerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VolunteerApplicationEvents");

            migrationBuilder.DropTable(
                name: "VolunteerApplications");

            migrationBuilder.DropIndex(
                name: "IX_Organizations_ApplicationsToken",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "CanRecruit",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ApplicationsOpen",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ApplicationsToken",
                table: "Organizations");
        }
    }
}
