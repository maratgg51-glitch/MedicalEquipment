using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MyMvcApp.Data;

#nullable disable

namespace MyMvcApp.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261217210000_AddMaintenanceContractStartAndOrganizationLicense")]
public partial class AddMaintenanceContractStartAndOrganizationLicense : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "MaintenanceContractValidFrom",
            table: "medical_equipment",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "MaintenanceOrganizationLicenseNumber",
            table: "medical_equipment",
            type: "TEXT",
            maxLength: 5000,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "MaintenanceContractValidFrom",
            table: "medical_equipment");

        migrationBuilder.DropColumn(
            name: "MaintenanceOrganizationLicenseNumber",
            table: "medical_equipment");
    }
}
