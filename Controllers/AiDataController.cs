using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;

namespace MyMvcApp.Controllers;

[ApiController]
[Route("api/ai/data")]
public sealed class AiDataController(ApplicationDbContext db) : ControllerBase
{
    // Только чтение: AI получает структурированные поля, но не пути к файлам и не содержимое документов.
    [HttpGet("equipment")]
    public async Task<IActionResult> Equipment([FromQuery] string? q, CancellationToken ct)
    {
        var query = db.MedicalEquipments.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.Name.Contains(term)
                || (x.InventoryNumber != null && x.InventoryNumber.Contains(term))
                || (x.SerialNumber != null && x.SerialNumber.Contains(term))
                || (x.RegistrationNumber != null && x.RegistrationNumber.Contains(term))
                || (x.Manufacturer != null && x.Manufacturer.Contains(term)));
        }
        var items = await query.OrderBy(x => x.Name).Take(50)
            .Select(x => new {
                x.Id, x.Name, x.InventoryNumber, x.SerialNumber, x.RegistrationNumber,
                x.Manufacturer, x.Model, x.InventoryType, x.ClassRisk, x.Location,
                x.ResponsiblePerson, x.IsActive, x.LastMaintenanceDate, x.NextMaintenanceDate,
                x.MaintenanceOrganization, x.MaintenanceOrganizationLicenseNumber,
                x.MaintenanceContractNumber, x.MaintenanceContractValidFrom, x.MaintenanceContractValidUntil
            }).ToListAsync(ct);
        return Ok(new { count = items.Count, items });
    }

    [HttpGet("equipment/{id:int}")]
    public async Task<IActionResult> EquipmentDetails(int id, CancellationToken ct)
    {
        var item = await db.MedicalEquipments.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new {
                x.Id, x.Name, x.InventoryNumber, x.SerialNumber, x.RegistrationNumber,
                x.Manufacturer, x.Model, x.CountryOfOrigin, x.InventoryType, x.ClassRisk,
                x.OkofCode, x.TechnicalSpecification, x.ReleaseDate, x.CommissioningDate,
                x.DecommissioningDate, x.Location, x.ResponsiblePerson, x.IsActive,
                x.LastMaintenanceDate, x.NextMaintenanceDate, x.MaintenanceNotes,
                x.MaintenanceOrganization, x.MaintenanceOrganizationLicenseNumber,
                x.MaintenanceContractNumber, x.MaintenanceContractValidFrom, x.MaintenanceContractValidUntil,
                x.ManualFilePath, x.CertificateFilePath
            }).FirstOrDefaultAsync(ct);
        if (item == null) return NotFound(new { error = "Оборудование не найдено." });
        var history = await db.MaintenanceRecords.AsNoTracking()
            .Where(x => x.MedicalEquipmentId == id)
            .OrderByDescending(x => x.MaintenanceDate)
            .Select(x => new { x.MaintenanceDate, x.ContractName, x.ContractNumber, x.Organization, x.Notes })
            .ToListAsync(ct);
        return Ok(new { equipment = item, maintenanceHistory = history });
    }

    [HttpGet("staff")]
    public async Task<IActionResult> Staff([FromQuery] string? q, CancellationToken ct)
    {
        var query = db.StaffMembers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.FullName.Contains(term)
                || (x.PersonnelNumber != null && x.PersonnelNumber.Contains(term))
                || (x.Position != null && x.Position.Contains(term))
                || (x.Department != null && x.Department.Contains(term)));
        }
        var items = await query.OrderBy(x => x.FullName).Take(50)
            .Select(x => new {
                x.Id, x.FullName, x.PersonnelNumber, x.StaffCategory, x.Position,
                x.MedicalSpecialty, x.Department, x.EmploymentType, x.IsActive,
                x.AccreditationNumber, x.AccreditationValidUntil,
                x.LastMedicalExamDate, x.NextMedicalExamDate, x.SoutClass, x.SoutDate
            }).ToListAsync(ct);
        return Ok(new { count = items.Count, items });
    }

    [HttpGet("staff/{id:int}")]
    public async Task<IActionResult> StaffDetails(int id, CancellationToken ct)
    {
        var item = await db.StaffMembers.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new {
                x.Id, x.FullName, x.PersonnelNumber, x.StaffCategory, x.Position,
                x.MedicalSpecialty, x.Department, x.EmploymentType, x.HireDate, x.TerminationDate,
                x.Education, x.QualificationCategory, x.AccreditationNumber, x.AccreditationValidUntil,
                x.LastMedicalExamDate, x.NextMedicalExamDate, x.SoutClass, x.SoutDate,
                x.IsActive, x.Notes
            }).FirstOrDefaultAsync(ct);
        if (item == null) return NotFound(new { error = "Сотрудник не найден." });
        var accreditations = await db.StaffAccreditations.AsNoTracking()
            .Where(x => x.StaffMemberId == id)
            .OrderByDescending(x => x.UploadedAt)
            .Select(x => new { x.FileName, x.UploadedAt })
            .ToListAsync(ct);
        return Ok(new { staff = item, accreditations });
    }

    // Это проверка полноты учётных данных, а не юридическое заключение о соответствии законодательству.
    [HttpGet("compliance")]
    public async Task<IActionResult> Compliance(CancellationToken ct)
    {
        var equipment = await db.MedicalEquipments.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var findings = new List<object>();
        foreach (var x in equipment)
        {
            if (string.IsNullOrWhiteSpace(x.RegistrationNumber))
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Не заполнен номер РУ / реестровой записи." });
            if (x.NextMaintenanceDate == null)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Не указана дата планового ТО." });
            else if (x.NextMaintenanceDate.Value.Date < DateTime.Today)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "warning", issue = "Дата планового ТО прошла." });
            if (string.IsNullOrWhiteSpace(x.MaintenanceContractNumber))
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Не указан номер договора ТО." });
            if (x.MaintenanceContractValidUntil.HasValue && x.MaintenanceContractValidUntil.Value.Date < DateTime.Today)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "warning", issue = "Срок договора ТО истёк." });
            if (string.IsNullOrWhiteSpace(x.ManualFilePath))
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "В карточке не прикреплено руководство по эксплуатации." });
        }
        return Ok(new {
            checkedAt = DateTime.Now,
            activeEquipmentCount = equipment.Count,
            findingsCount = findings.Count,
            disclaimer = "Автоматическая проверка заполненности карточек и контрольных дат. Не подтверждает юридическое соответствие и не заменяет проверку первичных документов и актуальных нормативных актов.",
            findings
        });
    }

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] string type = "equipment", CancellationToken ct = default)
    {
        var rows = new List<string>();
        switch (type.Trim().ToLowerInvariant())
        {
            case "equipment":
                rows.Add(Csv("ID", "Наименование", "Инвентарный номер", "Номер РУ", "Производитель", "Модель", "Кабинет", "Ответственный", "Следующее ТО", "Договор ТО", "Договор действует до", "Статус"));
                var equipment = await db.MedicalEquipments.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct);
                rows.AddRange(equipment.Select(x => Csv(x.Id.ToString(), x.Name, x.InventoryNumber, x.RegistrationNumber, x.Manufacturer, x.Model, x.Location, x.ResponsiblePerson, Date(x.NextMaintenanceDate), x.MaintenanceContractNumber, Date(x.MaintenanceContractValidUntil), x.IsActive ? "В эксплуатации" : "Списано")));
                break;
            case "staff":
                rows.Add(Csv("ID", "ФИО", "Табельный номер", "Категория", "Должность", "Специальность", "Подразделение", "Аккредитация до", "Следующий медосмотр", "Класс СОУТ", "Статус"));
                var staff = await db.StaffMembers.AsNoTracking().OrderBy(x => x.FullName).ToListAsync(ct);
                rows.AddRange(staff.Select(x => Csv(x.Id.ToString(), x.FullName, x.PersonnelNumber, x.StaffCategory, x.Position, x.MedicalSpecialty, x.Department, Date(x.AccreditationValidUntil), Date(x.NextMedicalExamDate), x.SoutClass, x.IsActive ? "Работает" : "Не работает")));
                break;
            case "maintenance":
                rows.Add(Csv("Инвентарный номер", "Оборудование", "Дата ТО", "Договор", "Номер договора", "Организация", "Примечание"));
                var records = await db.MaintenanceRecords.AsNoTracking().Include(x => x.MedicalEquipment).OrderByDescending(x => x.MaintenanceDate).ToListAsync(ct);
                rows.AddRange(records.Select(x => Csv(x.MedicalEquipment?.InventoryNumber, x.MedicalEquipment?.Name, Date(x.MaintenanceDate), x.ContractName, x.ContractNumber, x.Organization, x.Notes)));
                break;
            case "contracts":
                rows.Add(Csv("Инвентарный номер", "Оборудование", "Организация ТО", "Лицензия", "Номер договора", "Действует с", "Действует до"));
                var contracts = await db.MedicalEquipments.AsNoTracking().Where(x => x.MaintenanceContractNumber != null || x.MaintenanceOrganization != null).OrderBy(x => x.Name).ToListAsync(ct);
                rows.AddRange(contracts.Select(x => Csv(x.InventoryNumber, x.Name, x.MaintenanceOrganization, x.MaintenanceOrganizationLicenseNumber, x.MaintenanceContractNumber, Date(x.MaintenanceContractValidFrom), Date(x.MaintenanceContractValidUntil))));
                break;
            default:
                return BadRequest(new { error = "Тип отчёта: equipment, staff, maintenance или contracts." });
        }
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", rows))).ToArray();
        return File(bytes, "text/csv; charset=utf-8", $"MedAI_{type.ToLowerInvariant()}_{DateTime.Now:yyyyMMdd_HHmm}.csv");
    }

    private static string Date(DateTime? value) => value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    private static string Csv(params string?[] values) => string.Join(";", values.Select(value => {
        var cell = value?.Replace("\r", " ").Replace("\n", " ").Trim() ?? "";
        if (cell.Length > 0 && "=+-@".Contains(cell[0])) cell = "'" + cell;
        return "\"" + cell.Replace("\"", "\"\"") + "\"";
    }));
}
