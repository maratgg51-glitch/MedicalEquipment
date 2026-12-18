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
                HasManualFile = x.ManualFilePath != null && x.ManualFilePath != "",
                HasCertificateFile = x.CertificateFilePath != null && x.CertificateFilePath != "",
                HasMaintenanceContractFile = x.MaintenanceContractFilePath != null && x.MaintenanceContractFilePath != ""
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
                x.IsActive
            }).FirstOrDefaultAsync(ct);
        if (item == null) return NotFound(new { error = "Сотрудник не найден." });
        var accreditations = await db.StaffAccreditations.AsNoTracking()
            .Where(x => x.StaffMemberId == id)
            .OrderByDescending(x => x.UploadedAt)
            .Select(x => new { x.FileName, x.UploadedAt })
            .ToListAsync(ct);
        return Ok(new { staff = item, accreditations });
    }

    // Запись разрешена только после явного подтверждения в интерфейсе помощника.
    [HttpPost("equipment")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateEquipment([FromBody] EquipmentInput input, CancellationToken ct)
    {
        if (input.Confirmed != true) return BadRequest(new { error = "Требуется подтверждение создания записи." });
        if (string.IsNullOrWhiteSpace(input.Name)) return BadRequest(new { error = "Укажите наименование оборудования." });
        if (!string.IsNullOrWhiteSpace(input.InventoryNumber))
        {
            var number = input.InventoryNumber.Trim();
            var exists = await db.MedicalEquipments.AsNoTracking().AnyAsync(x => x.InventoryNumber != null && x.InventoryNumber.ToLower() == number.ToLower(), ct);
            if (exists) return Conflict(new { error = "Оборудование с таким инвентарным номером уже существует." });
        }
        var item = new MyMvcApp.Models.MedicalEquipment();
        Apply(item, input);
        db.MedicalEquipments.Add(item);
        await db.SaveChangesAsync(ct);
        return Ok(new { saved = true, id = item.Id, name = item.Name });
    }

    [HttpPut("equipment/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateEquipment(int id, [FromBody] EquipmentInput input, CancellationToken ct)
    {
        if (input.Confirmed != true) return BadRequest(new { error = "Требуется подтверждение изменения записи." });
        var item = await db.MedicalEquipments.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound(new { error = "Оборудование не найдено." });
        if (input.Name != null && string.IsNullOrWhiteSpace(input.Name))
            return BadRequest(new { error = "Наименование оборудования не может быть пустым." });
        if (!HasAnyValue(input.Name, input.InventoryNumber, input.RegistrationNumber, input.SerialNumber,
            input.Manufacturer, input.Model, input.InventoryType, input.ClassRisk, input.Location,
            input.ResponsiblePerson, input.NextMaintenanceDate, input.MaintenanceOrganization,
            input.MaintenanceOrganizationLicenseNumber, input.MaintenanceContractNumber,
            input.MaintenanceContractValidFrom, input.MaintenanceContractValidUntil, input.IsActive))
            return BadRequest(new { error = "Укажите хотя бы одно поле для изменения." });
        if (!string.IsNullOrWhiteSpace(input.InventoryNumber))
        {
            var number = input.InventoryNumber.Trim();
            var exists = await db.MedicalEquipments.AsNoTracking().AnyAsync(x => x.Id != id && x.InventoryNumber != null && x.InventoryNumber.ToLower() == number.ToLower(), ct);
            if (exists) return Conflict(new { error = "Такой инвентарный номер уже занят." });
        }
        Apply(item, input);
        await db.SaveChangesAsync(ct);
        return Ok(new { saved = true, id = item.Id, name = item.Name });
    }

    [HttpPost("staff")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateStaff([FromBody] StaffInput input, CancellationToken ct)
    {
        if (input.Confirmed != true) return BadRequest(new { error = "Требуется подтверждение создания записи." });
        if (string.IsNullOrWhiteSpace(input.FullName) || string.IsNullOrWhiteSpace(input.StaffCategory)) return BadRequest(new { error = "Укажите ФИО и категорию сотрудника." });
        if (!string.IsNullOrWhiteSpace(input.PersonnelNumber) &&
            await db.StaffMembers.AsNoTracking().AnyAsync(x => x.PersonnelNumber != null
                && x.PersonnelNumber.ToLower() == input.PersonnelNumber.Trim().ToLower(), ct))
            return Conflict(new { error = "Такой табельный номер уже существует." });
        var item = new MyMvcApp.Models.StaffMember();
        Apply(item, input);
        db.StaffMembers.Add(item);
        await db.SaveChangesAsync(ct);
        return Ok(new { saved = true, id = item.Id, name = item.FullName });
    }

    [HttpPut("staff/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStaff(int id, [FromBody] StaffInput input, CancellationToken ct)
    {
        if (input.Confirmed != true) return BadRequest(new { error = "Требуется подтверждение изменения записи." });
        var item = await db.StaffMembers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (item == null) return NotFound(new { error = "Сотрудник не найден." });
        if (input.FullName != null && string.IsNullOrWhiteSpace(input.FullName))
            return BadRequest(new { error = "ФИО сотрудника не может быть пустым." });
        if (input.StaffCategory != null && string.IsNullOrWhiteSpace(input.StaffCategory))
            return BadRequest(new { error = "Категория сотрудника не может быть пустой." });
        if (input.EmploymentType != null && string.IsNullOrWhiteSpace(input.EmploymentType))
            return BadRequest(new { error = "Вид договора не может быть пустым." });
        if (!HasAnyValue(input.FullName, input.PersonnelNumber, input.StaffCategory, input.Position,
            input.MedicalSpecialty, input.Department, input.EmploymentType, input.AccreditationNumber,
            input.AccreditationValidUntil, input.NextMedicalExamDate, input.SoutClass, input.IsActive))
            return BadRequest(new { error = "Укажите хотя бы одно поле для изменения." });
        if (!string.IsNullOrWhiteSpace(input.PersonnelNumber) &&
            await db.StaffMembers.AsNoTracking().AnyAsync(x => x.Id != id && x.PersonnelNumber != null
                && x.PersonnelNumber.ToLower() == input.PersonnelNumber.Trim().ToLower(), ct))
            return Conflict(new { error = "Такой табельный номер уже существует." });
        Apply(item, input);
        await db.SaveChangesAsync(ct);
        return Ok(new { saved = true, id = item.Id, name = item.FullName });
    }

    private static void Apply(MyMvcApp.Models.MedicalEquipment item, EquipmentInput x)
    {
        if (x.Name != null) item.Name = x.Name.Trim();
        if (x.InventoryNumber != null) item.InventoryNumber = Clean(x.InventoryNumber);
        if (x.RegistrationNumber != null) item.RegistrationNumber = Clean(x.RegistrationNumber);
        if (x.SerialNumber != null) item.SerialNumber = Clean(x.SerialNumber);
        if (x.Manufacturer != null) item.Manufacturer = Clean(x.Manufacturer);
        if (x.Model != null) item.Model = Clean(x.Model);
        if (x.InventoryType != null) item.InventoryType = Clean(x.InventoryType);
        if (x.ClassRisk != null) item.ClassRisk = Clean(x.ClassRisk);
        if (x.Location != null) item.Location = Clean(x.Location);
        if (x.ResponsiblePerson != null) item.ResponsiblePerson = Clean(x.ResponsiblePerson);
        if (x.NextMaintenanceDate.HasValue) item.NextMaintenanceDate = x.NextMaintenanceDate;
        if (x.MaintenanceOrganization != null) item.MaintenanceOrganization = Clean(x.MaintenanceOrganization);
        if (x.MaintenanceOrganizationLicenseNumber != null) item.MaintenanceOrganizationLicenseNumber = Clean(x.MaintenanceOrganizationLicenseNumber);
        if (x.MaintenanceContractNumber != null) item.MaintenanceContractNumber = Clean(x.MaintenanceContractNumber);
        if (x.MaintenanceContractValidFrom.HasValue) item.MaintenanceContractValidFrom = x.MaintenanceContractValidFrom;
        if (x.MaintenanceContractValidUntil.HasValue) item.MaintenanceContractValidUntil = x.MaintenanceContractValidUntil;
        if (x.IsActive.HasValue) item.IsActive = x.IsActive.Value;
    }

    private static void Apply(MyMvcApp.Models.StaffMember item, StaffInput x)
    {
        if (x.FullName != null) item.FullName = x.FullName.Trim();
        if (x.PersonnelNumber != null) item.PersonnelNumber = Clean(x.PersonnelNumber);
        if (x.StaffCategory != null) item.StaffCategory = x.StaffCategory.Trim();
        if (x.Position != null) item.Position = Clean(x.Position);
        if (x.MedicalSpecialty != null) item.MedicalSpecialty = Clean(x.MedicalSpecialty);
        if (x.Department != null) item.Department = Clean(x.Department);
        if (x.EmploymentType != null) item.EmploymentType = x.EmploymentType.Trim();
        if (x.AccreditationNumber != null) item.AccreditationNumber = Clean(x.AccreditationNumber);
        if (x.AccreditationValidUntil.HasValue) item.AccreditationValidUntil = x.AccreditationValidUntil;
        if (x.NextMedicalExamDate.HasValue) item.NextMedicalExamDate = x.NextMedicalExamDate;
        if (x.SoutClass != null) item.SoutClass = Clean(x.SoutClass);
        if (x.IsActive.HasValue) item.IsActive = x.IsActive.Value;
    }

    private static bool HasAnyValue(params object?[] values) =>
        values.Any(value => value is not null && (value is not string text || !string.IsNullOrWhiteSpace(text)));

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed class EquipmentInput
    {
        public bool? Confirmed { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? Name { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(5000)]
        public string? InventoryNumber { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(5000)]
        public string? RegistrationNumber { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(5000)]
        public string? SerialNumber { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? Manufacturer { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? Model { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? InventoryType { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? ClassRisk { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(200)]
        public string? Location { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(200)]
        public string? ResponsiblePerson { get; set; }
        public DateTime? NextMaintenanceDate { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(10000)]
        public string? MaintenanceOrganization { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(5000)]
        public string? MaintenanceOrganizationLicenseNumber { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(5000)]
        public string? MaintenanceContractNumber { get; set; }
        public DateTime? MaintenanceContractValidFrom { get; set; }
        public DateTime? MaintenanceContractValidUntil { get; set; }
        public bool? IsActive { get; set; }
    }

    public sealed class StaffInput
    {
        public bool? Confirmed { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(200)]
        public string? FullName { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(50)]
        public string? PersonnelNumber { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(100)]
        public string? StaffCategory { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(150)]
        public string? Position { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(150)]
        public string? MedicalSpecialty { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(150)]
        public string? Department { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(100)]
        public string? EmploymentType { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(100)]
        public string? AccreditationNumber { get; set; }
        public DateTime? AccreditationValidUntil { get; set; }
        public DateTime? NextMedicalExamDate { get; set; }
        [System.ComponentModel.DataAnnotations.StringLength(50)]
        public string? SoutClass { get; set; }
        public bool? IsActive { get; set; }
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
            if (!string.IsNullOrWhiteSpace(x.MaintenanceOrganization) && string.IsNullOrWhiteSpace(x.MaintenanceOrganizationLicenseNumber))
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Не указан номер лицензии организации ТО; проверьте применимость лицензионных требований." });
            if (!string.IsNullOrWhiteSpace(x.MaintenanceContractNumber) && !x.MaintenanceContractValidFrom.HasValue)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Не указана дата начала действия договора ТО." });
            if (x.MaintenanceContractValidFrom.HasValue && x.MaintenanceContractValidUntil.HasValue
                && x.MaintenanceContractValidFrom.Value.Date > x.MaintenanceContractValidUntil.Value.Date)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "warning", issue = "Дата начала договора позже даты окончания." });
            if (x.MaintenanceContractValidUntil.HasValue && x.MaintenanceContractValidUntil.Value.Date < DateTime.Today)
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "warning", issue = "Срок договора ТО истёк." });
            else if (x.MaintenanceContractValidUntil.HasValue && x.MaintenanceContractValidUntil.Value.Date <= DateTime.Today.AddDays(30))
                findings.Add(new { equipmentId = x.Id, equipment = x.Name, severity = "attention", issue = "Договор ТО истекает в ближайшие 30 дней." });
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
