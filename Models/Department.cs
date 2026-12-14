using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace MyMvcApp.Models;
[Table("departments")]
public class Department
{
 [Key] public int Id { get; set; }
 [Required(ErrorMessage = "Введите название подразделения"), StringLength(150)]
 [Display(Name = "Название подразделения")] public string Name { get; set; } = "";
 [StringLength(50000)] public string? PolicyFilePath { get; set; }
 [StringLength(255)] public string? PolicyFileName { get; set; }
 public ICollection<DepartmentRoom> Rooms { get; set; } = new List<DepartmentRoom>();
}