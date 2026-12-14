using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MyMvcApp.Models;

[Table("departments")]
public class Department
{
    [Key]
    public int Id { get; set; }

    [Required(ErrorMessage = "Введите название подразделения")]
    [StringLength(150)]
    [Display(Name = "Название подразделения")]
    public string Name { get; set; } = "";
}
