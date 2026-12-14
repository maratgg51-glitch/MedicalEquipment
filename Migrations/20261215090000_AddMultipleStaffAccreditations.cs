using System;
using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace MyMvcApp.Migrations;
public partial class AddMultipleStaffAccreditations : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "staff_accreditations",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false).Annotation("Sqlite:Autoincrement", true),
                StaffMemberId = table.Column<int>(type: "INTEGER", nullable: false),
                FilePath = table.Column<string>(type: "TEXT", maxLength: 50000, nullable: false),
                FileName = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                UploadedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_staff_accreditations", x => x.Id);
                table.ForeignKey(name: "FK_staff_accreditations_staff_members_StaffMemberId", column: x => x.StaffMemberId,
                    principalTable: "staff_members", principalColumn: "Id", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex(name: "IX_staff_accreditations_StaffMemberId", table: "staff_accreditations", column: "StaffMemberId");
        migrationBuilder.Sql("""
            INSERT INTO staff_accreditations (StaffMemberId, FilePath, FileName, UploadedAt)
            SELECT Id, AccreditationFilePath, 'Ранее прикреплённая аккредитация', CURRENT_TIMESTAMP
            FROM staff_members WHERE AccreditationFilePath IS NOT NULL AND TRIM(AccreditationFilePath) <> '';
            UPDATE staff_members SET AccreditationFilePath = NULL
            WHERE AccreditationFilePath IS NOT NULL AND TRIM(AccreditationFilePath) <> '';
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE staff_members
            SET AccreditationFilePath = (
                SELECT FilePath FROM staff_accreditations
                WHERE staff_accreditations.StaffMemberId = staff_members.Id
                ORDER BY Id LIMIT 1
            )
            WHERE EXISTS (
                SELECT 1 FROM staff_accreditations
                WHERE staff_accreditations.StaffMemberId = staff_members.Id
            );
            """);
        migrationBuilder.DropTable(name: "staff_accreditations");
    }
}