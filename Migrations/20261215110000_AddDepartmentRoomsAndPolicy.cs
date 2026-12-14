using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace MyMvcApp.Migrations;
public partial class AddDepartmentRoomsAndPolicy : Migration
{
 protected override void Up(MigrationBuilder migrationBuilder)
 {
  migrationBuilder.AddColumn<string>(name:"PolicyFilePath",table:"departments",type:"TEXT",maxLength:50000,nullable:true);
  migrationBuilder.AddColumn<string>(name:"PolicyFileName",table:"departments",type:"TEXT",maxLength:255,nullable:true);
  migrationBuilder.CreateTable(name:"department_rooms",columns:table=>new
  {Id=table.Column<int>(type:"INTEGER",nullable:false).Annotation("Sqlite:Autoincrement",true),DepartmentId=table.Column<int>(type:"INTEGER",nullable:false),Name=table.Column<string>(type:"TEXT",maxLength:200,nullable:false)},
  constraints:table=>{table.PrimaryKey("PK_department_rooms",x=>x.Id);table.ForeignKey("FK_department_rooms_departments_DepartmentId",x=>x.DepartmentId,"departments","Id",onDelete:ReferentialAction.Cascade);});
  migrationBuilder.CreateIndex(name:"IX_department_rooms_DepartmentId_Name",table:"department_rooms",columns:new[]{"DepartmentId","Name"},unique:true);
 }
 protected override void Down(MigrationBuilder migrationBuilder){migrationBuilder.DropTable(name:"department_rooms");migrationBuilder.DropColumn(name:"PolicyFilePath",table:"departments");migrationBuilder.DropColumn(name:"PolicyFileName",table:"departments");}
}