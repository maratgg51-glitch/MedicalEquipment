using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace MyMvcApp.Models;
[Table("staff_accreditations")]
public class StaffAccreditation
{
    [Key] public int Id { get; set; }
    public int StaffMemberId { get; set; }
    [Required, StringLength(50000)] public string FilePath { get; set; } = "";
    [Required, StringLength(255)] public string FileName { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.Now;
    public StaffMember? StaffMember { get; set; }
}