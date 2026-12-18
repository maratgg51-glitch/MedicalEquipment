using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyMvcApp.Data;

#nullable disable

namespace MyMvcApp.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261218170000_MovePolyclinicCabinetsIntoRooms")]
public partial class MovePolyclinicCabinetsIntoRooms : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Convert legacy entries such as "Поликлиника / Кабинет врача-..." into rooms
        // of the existing "Поликлиника" department.
        migrationBuilder.Sql("""
            INSERT OR IGNORE INTO department_rooms (DepartmentId, Name)
            SELECT parent.Id,
                   TRIM(SUBSTR(child.Name, LENGTH(parent.Name) + 4))
            FROM departments AS child
            INNER JOIN departments AS parent
                ON parent.Name = 'Поликлиника'
            WHERE child.Id <> parent.Id
              AND child.Name LIKE parent.Name || ' / %';
            """);

        // Keep employees assigned to the clinic department after consolidating the directory.
        migrationBuilder.Sql("""
            UPDATE staff_members
            SET Department = 'Поликлиника'
            WHERE Department LIKE 'Поликлиника / %';
            """);

        migrationBuilder.Sql("""
            DELETE FROM departments
            WHERE Name LIKE 'Поликлиника / %'
              AND EXISTS (SELECT 1 FROM departments WHERE Name = 'Поликлиника');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Restore former department labels from room names. Existing room records remain
        // available as rooms, so rollback does not discard directory data.
        migrationBuilder.Sql("""
            INSERT OR IGNORE INTO departments (Name)
            SELECT 'Поликлиника / ' || Name
            FROM department_rooms
            WHERE DepartmentId = (SELECT Id FROM departments WHERE Name = 'Поликлиника' LIMIT 1);
            """);
    }
}
