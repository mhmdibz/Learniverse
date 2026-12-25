using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Learniverse.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveTeacherVerificationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "TeacherProfiles");

            migrationBuilder.DropColumn(
                name: "VerificationStatus",
                table: "TeacherProfiles");

            migrationBuilder.DropColumn(
                name: "VerifiedAtUtc",
                table: "TeacherProfiles");

            migrationBuilder.DropColumn(
                name: "VerifiedBy",
                table: "TeacherProfiles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "TeacherProfiles",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerificationStatus",
                table: "TeacherProfiles",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAtUtc",
                table: "TeacherProfiles",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VerifiedBy",
                table: "TeacherProfiles",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);
        }
    }
}
