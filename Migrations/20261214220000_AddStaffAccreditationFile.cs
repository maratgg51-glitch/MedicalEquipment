using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MyMvcApp.Migrations;

public partial class AddStaffAccreditationFile : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "AccreditationFilePath",
            table: "staff_members",
            type: "TEXT",
            maxLength: 50000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AccreditationFilePath",
            table: "staff_members");
    }
}
