using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MyMvcApp.Models;

[Table("staff_members")]
public class StaffMember
{
    [Key] public int Id { get; set; }
    [Required(ErrorMessage = "Укажите ФИО сотрудника"), StringLength(200)]
    [Display(Name = "ФИО сотрудника")]
    public string FullName { get; set; } = "";
    [StringLength(50), Display(Name = "Табельный номер")]
    public string? PersonnelNumber { get; set; }
    [Required(ErrorMessage = "Выберите категорию персонала"), StringLength(100)]
    [Display(Name = "Категория персонала")]
    public string StaffCategory { get; set; } = "Врач";
    [StringLength(150), Display(Name = "Должность")]
    public string? Position { get; set; }
    [StringLength(150), Display(Name = "Медицинская специальность")]
    public string? MedicalSpecialty { get; set; }
    [StringLength(150), Display(Name = "Подразделение")]
    public string? Department { get; set; }
    [Display(Name = "Кабинет")]
    public int? DepartmentRoomId { get; set; }
    public DepartmentRoom? DepartmentRoom { get; set; }
    [StringLength(100), Display(Name = "Вид договора")]
    public string EmploymentType { get; set; } = "Трудовой договор";
    [DataType(DataType.Date), Display(Name = "Дата приёма")]
    public DateTime? HireDate { get; set; }
    [DataType(DataType.Date), Display(Name = "Дата увольнения")]
    public DateTime? TerminationDate { get; set; }
    [StringLength(250), Display(Name = "Образование")]
    public string? Education { get; set; }
    [StringLength(150), Display(Name = "Квалификационная категория")]
    public string? QualificationCategory { get; set; }
    [StringLength(100), Display(Name = "Номер аккредитации")]
    public string? AccreditationNumber { get; set; }
    [DataType(DataType.Date), Display(Name = "Аккредитация / сертификат действует до")]
    public DateTime? AccreditationValidUntil { get; set; }
    [StringLength(50000), Display(Name = "Скан-копия аккредитации")]
    public string? AccreditationFilePath { get; set; }
    public ICollection<StaffAccreditation> Accreditations { get; set; } = new List<StaffAccreditation>();
    [StringLength(50000), Display(Name = "Скан-копия медосмотра")]
    public string? MedicalExamFilePath { get; set; }
    [DataType(DataType.Date), Display(Name = "Дата последнего медосмотра")]
    public DateTime? LastMedicalExamDate { get; set; }
    [DataType(DataType.Date), Display(Name = "Следующий медосмотр")]
    public DateTime? NextMedicalExamDate { get; set; }
    [StringLength(50), Display(Name = "Класс условий труда по СОУТ")]
    public string? SoutClass { get; set; }
    [DataType(DataType.Date), Display(Name = "Дата СОУТ рабочего места")]
    public DateTime? SoutDate { get; set; }
    [Display(Name = "Работает в клинике")]
    public bool IsActive { get; set; } = true;
    [StringLength(5000), Display(Name = "Примечания")]
    public string? Notes { get; set; }
}