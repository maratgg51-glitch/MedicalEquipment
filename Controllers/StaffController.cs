using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;
using System.Text;

namespace MyMvcApp.Controllers;

public class StaffController : Controller
{
    private const string AccreditationFolder = "staff-accreditations";
    private const string MedicalExamFolder = "staff-medical-exams";
    private const long MaxAccreditationFileSize = 20 * 1024 * 1024;
    private static readonly HashSet<string> AllowedAccreditationExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".jpg", ".jpeg", ".png" };

    private readonly ApplicationDbContext _context;
    private readonly AppPaths _paths;

    public StaffController(ApplicationDbContext context, AppPaths paths)
    {
        _context = context;
        _paths = paths;
    }

    public async Task<IActionResult> Index(string? search, string? category, string? department, string? status)
    {
        var query = _context.StaffMembers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(x => x.FullName.Contains(term)
                || (x.Position != null && x.Position.Contains(term))
                || (x.MedicalSpecialty != null && x.MedicalSpecialty.Contains(term))
                || (x.PersonnelNumber != null && x.PersonnelNumber.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(category)) query = query.Where(x => x.StaffCategory == category);
        if (!string.IsNullOrWhiteSpace(department)) query = query.Where(x => x.Department == department);
        if (status == "active") query = query.Where(x => x.IsActive);
        else if (status == "inactive") query = query.Where(x => !x.IsActive);

        ViewBag.Search = search;
        ViewBag.Category = category;
        ViewBag.Department = department;
        ViewBag.Status = status;
        ViewBag.Categories = await _context.StaffMembers.AsNoTracking()
            .Select(x => x.StaffCategory).Distinct().OrderBy(x => x).ToListAsync();
        ViewBag.Departments = await _context.Departments.AsNoTracking()
            .OrderBy(x => x.Name).Select(x => x.Name).ToListAsync();
        return View(await query.OrderBy(x => x.FullName).ToListAsync());
    }

    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();
        var staff = await _context.StaffMembers.AsNoTracking()
            .Include(x => x.Accreditations.OrderBy(a => a.UploadedAt))
            .FirstOrDefaultAsync(x => x.Id == id.Value);
        return staff == null ? NotFound() : View(staff);
    }

    public async Task<IActionResult> Create()
    {
        await LoadDepartments();
        return View(new StaffMember());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StaffMember staff, List<IFormFile>? accreditationFiles, IFormFile? medicalExamFile)
    {
        Normalize(staff);
        await ValidateDepartmentRoom(staff);
        ValidateAccreditationFiles(accreditationFiles);
        ValidateMedicalExamFile(medicalExamFile);
        if (!ModelState.IsValid)
        {
            await LoadDepartments();
            return View(staff);
        }
        if (!string.IsNullOrWhiteSpace(staff.PersonnelNumber)
            && await _context.StaffMembers.AnyAsync(x => x.PersonnelNumber == staff.PersonnelNumber))
        {
            ModelState.AddModelError(nameof(staff.PersonnelNumber), "Такой табельный номер уже существует.");
            await LoadDepartments();
            return View(staff);
        }
        var newAccreditations = await SaveAccreditationFilesAsync(accreditationFiles);
        staff.Accreditations = newAccreditations;
        staff.MedicalExamFilePath = await SaveMedicalExamFileAsync(medicalExamFile);
        try
        {
            _context.StaffMembers.Add(staff);
            await _context.SaveChangesAsync();
        }
        catch
        {
            foreach (var document in newAccreditations) DeleteAccreditationFile(document.FilePath);
            DeleteMedicalExamFile(staff.MedicalExamFilePath);
            throw;
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var staff = await _context.StaffMembers.Include(x => x.Accreditations).FirstOrDefaultAsync(x => x.Id == id);
        if (staff == null) return NotFound();
        await LoadDepartments();
        return View(staff);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StaffMember staff, List<IFormFile>? accreditationFiles, IFormFile? medicalExamFile)
    {
        if (id != staff.Id) return NotFound();
        var existingFiles = await _context.StaffMembers.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new { x.AccreditationFilePath, x.MedicalExamFilePath })
            .FirstOrDefaultAsync();
        if (existingFiles == null) return NotFound();
        var existingAccreditation = existingFiles.AccreditationFilePath;
        var existingAccreditations = await _context.StaffAccreditations.AsNoTracking().Where(x => x.StaffMemberId == id).OrderByDescending(x => x.UploadedAt).ToListAsync();
        var existingMedicalExam = existingFiles.MedicalExamFilePath;

        Normalize(staff);
        await ValidateDepartmentRoom(staff);
        ValidateAccreditationFiles(accreditationFiles);
        ValidateMedicalExamFile(medicalExamFile);
        if (!ModelState.IsValid)
        {
            staff.AccreditationFilePath = existingAccreditation;
            staff.MedicalExamFilePath = existingMedicalExam;
            staff.Accreditations = existingAccreditations;
            await LoadDepartments();
            return View(staff);
        }
        if (!string.IsNullOrWhiteSpace(staff.PersonnelNumber)
            && await _context.StaffMembers.AnyAsync(x => x.Id != id && x.PersonnelNumber == staff.PersonnelNumber))
        {
            ModelState.AddModelError(nameof(staff.PersonnelNumber), "Такой табельный номер уже существует.");
            staff.AccreditationFilePath = existingAccreditation;
            staff.MedicalExamFilePath = existingMedicalExam;
            staff.Accreditations = existingAccreditations;
            await LoadDepartments();
            return View(staff);
        }

        var newAccreditations = await SaveAccreditationFilesAsync(accreditationFiles);
        var newMedicalExamPath = await SaveMedicalExamFileAsync(medicalExamFile);
        staff.AccreditationFilePath = existingAccreditation;
        staff.MedicalExamFilePath = newMedicalExamPath ?? existingMedicalExam;
        try
        {
            _context.Update(staff);
            foreach (var document in newAccreditations)
            {
                document.StaffMemberId = id;
                _context.StaffAccreditations.Add(document);
            }
            await _context.SaveChangesAsync();
        }
        catch
        {
            foreach (var document in newAccreditations) DeleteAccreditationFile(document.FilePath);
            DeleteMedicalExamFile(newMedicalExamPath);
            throw;
        }

        if (newMedicalExamPath != null && existingMedicalExam != null)
            DeleteMedicalExamFile(existingMedicalExam);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var staff = await _context.StaffMembers.Include(x => x.Accreditations).FirstOrDefaultAsync(x => x.Id == id);
        if (staff == null) return NotFound();
        _context.StaffMembers.Remove(staff);
        await _context.SaveChangesAsync();
        foreach (var document in staff.Accreditations) DeleteAccreditationFile(document.FilePath);
        DeleteAccreditationFile(staff.AccreditationFilePath);
        DeleteMedicalExamFile(staff.MedicalExamFilePath);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccreditation(int id, int staffId)
    {
        var document = await _context.StaffAccreditations.FirstOrDefaultAsync(x => x.Id == id && x.StaffMemberId == staffId);
        if (document == null) return NotFound();
        _context.StaffAccreditations.Remove(document);
        await _context.SaveChangesAsync();
        DeleteAccreditationFile(document.FilePath);
        return RedirectToAction(nameof(Details), new { id = staffId });
    }

    public async Task<IActionResult> Reports()
    {
        return View(await _context.StaffMembers.AsNoTracking().ToListAsync());
    }

    public async Task<IActionResult> ExportCsv()
    {
        var staff = await _context.StaffMembers.AsNoTracking().OrderBy(x => x.FullName).ToListAsync();
        var rows = new List<string>
        {
            CsvRow("ФИО", "Табельный номер", "Категория", "Должность", "Специальность",
                "Подразделение", "Вид договора", "Дата приёма", "Дата увольнения",
                "Образование", "Квалификационная категория", "Номер аккредитации", "Аккредитация действует до",
                "Последний медосмотр", "Следующий медосмотр", "Класс СОУТ", "Дата СОУТ", "Статус")
        };
        foreach (var x in staff)
            rows.Add(CsvRow(x.FullName, x.PersonnelNumber, x.StaffCategory, x.Position, x.MedicalSpecialty,
                x.Department, x.EmploymentType, Date(x.HireDate), Date(x.TerminationDate), x.Education,
                x.QualificationCategory, x.AccreditationNumber, Date(x.AccreditationValidUntil), Date(x.LastMedicalExamDate),
                Date(x.NextMedicalExamDate), ExcelText(x.SoutClass), Date(x.SoutDate), x.IsActive ? "Работает" : "Не работает"));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", rows))).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "Sotrudniki_kliniki.csv");
    }

    private void ValidateAccreditationFiles(List<IFormFile>? files)
    {
        if (files == null) return;
        foreach (var file in files.Where(x => x != null && x.Length > 0))
        {
            var extension = Path.GetExtension(Path.GetFileName(file.FileName));
            if (!AllowedAccreditationExtensions.Contains(extension))
                ModelState.AddModelError(nameof(StaffMember.AccreditationFilePath), $"Файл «{Path.GetFileName(file.FileName)}»: разрешены только PDF, JPG, JPEG и PNG.");
            if (file.Length > MaxAccreditationFileSize)
                ModelState.AddModelError(nameof(StaffMember.AccreditationFilePath), $"Файл «{Path.GetFileName(file.FileName)}» превышает 20 МБ.");
        }
    }

    private async Task<List<StaffAccreditation>> SaveAccreditationFilesAsync(List<IFormFile>? files)
    {
        var result = new List<StaffAccreditation>();
        if (files == null) return result;
        var directory = Path.Combine(_paths.DocsDirectory, AccreditationFolder);
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var file in files.Where(x => x != null && x.Length > 0))
            {
                var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
                if (!AllowedAccreditationExtensions.Contains(extension) || file.Length > MaxAccreditationFileSize)
                    throw new InvalidOperationException("Недопустимый файл аккредитации.");
                var storedName = $"accreditation_{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(directory, storedName);
                await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await file.CopyToAsync(stream);
                var displayName = Path.GetFileName(file.FileName);
                if (displayName.Length > 255) displayName = displayName[^255..];
                result.Add(new StaffAccreditation { FilePath = $"{AccreditationFolder}/{storedName}", FileName = displayName, UploadedAt = DateTime.Now });
            }
            return result;
        }
        catch
        {
            foreach (var document in result) DeleteAccreditationFile(document.FilePath);
            throw;
        }
    }

    private void ValidateMedicalExamFile(IFormFile? file)
    {
        if (file == null || file.Length == 0) return;
        var extension = Path.GetExtension(Path.GetFileName(file.FileName));
        if (!AllowedAccreditationExtensions.Contains(extension))
            ModelState.AddModelError(nameof(StaffMember.MedicalExamFilePath), "Разрешены только PDF, JPG, JPEG и PNG.");
        if (file.Length > MaxAccreditationFileSize)
            ModelState.AddModelError(nameof(StaffMember.MedicalExamFilePath), "Размер файла не должен превышать 20 МБ.");
    }

    private async Task<string?> SaveMedicalExamFileAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) return null;
        var extension = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
        if (!AllowedAccreditationExtensions.Contains(extension))
            throw new InvalidOperationException("Недопустимый формат файла медосмотра.");
        var directory = Path.Combine(_paths.DocsDirectory, MedicalExamFolder);
        Directory.CreateDirectory(directory);
        var fileName = $"medical_exam_{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(directory, fileName);
        await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            await file.CopyToAsync(stream);
        return $"{MedicalExamFolder}/{fileName}";
    }

    private void DeleteMedicalExamFile(string? relativePath) => DeleteAccreditationFile(relativePath);

    private void DeleteAccreditationFile(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return;

        var docsRoot = Path.GetFullPath(_paths.DocsDirectory) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(docsRoot, relativePath));
        if (!fullPath.StartsWith(docsRoot, StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
        }
        catch
        {
            // Не прерываем работу приложения, если файл временно занят.
        }
    }

    private async Task ValidateDepartmentRoom(StaffMember staff)
    {
        if (!staff.DepartmentRoomId.HasValue) return;
        var room = await _context.DepartmentRooms
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.Id == staff.DepartmentRoomId.Value);
        if (room == null || room.Department.Name != staff.Department)
            ModelState.AddModelError(nameof(staff.DepartmentRoomId), "Выберите кабинет выбранного подразделения.");
    }

    private async Task LoadDepartments()
    {
        ViewBag.DepartmentOptions = await _context.Departments.AsNoTracking()
            .OrderBy(x => x.Name).ToListAsync();
        ViewBag.DepartmentRoomOptions = await _context.DepartmentRooms.AsNoTracking()
            .OrderBy(x => x.Name).ToListAsync();
    }

    private static void Normalize(StaffMember staff)
    {
        staff.FullName = staff.FullName.Trim();
        staff.PersonnelNumber = Clean(staff.PersonnelNumber);
        staff.Position = Clean(staff.Position);
        staff.MedicalSpecialty = Clean(staff.MedicalSpecialty);
        staff.Department = Clean(staff.Department);
        staff.Education = Clean(staff.Education);
        staff.QualificationCategory = Clean(staff.QualificationCategory);
        staff.SoutClass = Clean(staff.SoutClass);
        staff.Notes = Clean(staff.Notes);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static string Date(DateTime? value) => value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "";
    // Апостроф заставляет Excel воспринимать класс СОУТ как текст, а не преобразовывать «2» в дату.
    private static string? ExcelText(string? value) => string.IsNullOrWhiteSpace(value) ? value : "'" + value.Trim();

    private static string CsvRow(params string?[] values) =>
        string.Join(";", values.Select(value =>
        {
            var cell = value?.Replace("\r", " ").Replace("\n", " ").Trim() ?? "";
            if (cell.Length > 0 && "=+-@".Contains(cell[0])) cell = "'" + cell;
            return "\"" + cell.Replace("\"", "\"\"") + "\"";
        }));
}