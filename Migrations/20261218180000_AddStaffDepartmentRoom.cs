using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyMvcApp.Data;

#nullable disable

namespace MyMvcApp.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261218180000_AddStaffDepartmentRoom")]
public partial class AddStaffDepartmentRoom : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "DepartmentRoomId",
            table: "staff_members",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_staff_members_DepartmentRoomId",
            table: "staff_members",
            column: "DepartmentRoomId");

        migrationBuilder.AddForeignKey(
            name: "FK_staff_members_department_rooms_DepartmentRoomId",
            table: "staff_members",
            column: "DepartmentRoomId",
            principalTable: "department_rooms",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_staff_members_department_rooms_DepartmentRoomId", table: "staff_members");
        migrationBuilder.DropIndex(name: "IX_staff_members_DepartmentRoomId", table: "staff_members");
        migrationBuilder.DropColumn(name: "DepartmentRoomId", table: "staff_members");
    }
}
