using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyMvcApp.Migrations;

public partial class AddStaffMedicalExamFile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "MedicalExamFilePath",
            table: "staff_members",
            type: "TEXT",
            maxLength: 50000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MedicalExamFilePath",
            table: "staff_members");
    }
}