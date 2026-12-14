using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyMvcApp.Data;

#nullable disable

namespace MyMvcApp.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261214210000_AddDepartmentsDirectory")]
public partial class AddDepartmentsDirectory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "departments",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_departments", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_departments_Name",
            table: "departments",
            column: "Name",
            unique: true);

        // Переносим все уже используемые подразделения в новый справочник.
        migrationBuilder.Sql("""
            INSERT OR IGNORE INTO departments (Name)
            SELECT DISTINCT TRIM(Department)
            FROM staff_members
            WHERE Department IS NOT NULL AND TRIM(Department) <> '';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "departments");
    }
}
