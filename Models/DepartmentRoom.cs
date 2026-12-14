using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace MyMvcApp.Models;
[Table("department_rooms")]
public class DepartmentRoom
{
 [Key] public int Id { get; set; }
 [Required] public int DepartmentId { get; set; }
 [Required(ErrorMessage = "Введите название кабинета"), StringLength(200)]
 [Display(Name = "Кабинет")] public string Name { get; set; } = "";
 public Department Department { get; set; } = null!;
}