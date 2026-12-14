using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;
using System.Text;

namespace MyMvcApp.Controllers;

public class StaffController : Controller
{
    private readonly ApplicationDbContext _context;

    public StaffController(ApplicationDbContext context) => _context = context;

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
    public async Task<IActionResult> Create(StaffMember staff)
    {
        Normalize(staff);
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
        _context.StaffMembers.Add(staff);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var staff = await _context.StaffMembers.FindAsync(id);
        if (staff == null) return NotFound();
        await LoadDepartments();
        return View(staff);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StaffMember staff)
    {
        if (id != staff.Id) return NotFound();
        Normalize(staff);
        if (!ModelState.IsValid)
        {
            await LoadDepartments();
            return View(staff);
        }
        if (!string.IsNullOrWhiteSpace(staff.PersonnelNumber)
            && await _context.StaffMembers.AnyAsync(x => x.Id != id && x.PersonnelNumber == staff.PersonnelNumber))
        {
            ModelState.AddModelError(nameof(staff.PersonnelNumber), "Такой табельный номер уже существует.");
            await LoadDepartments();
            return View(staff);
        }
        _context.Update(staff);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var staff = await _context.StaffMembers.FindAsync(id);
        if (staff == null) return NotFound();
        _context.StaffMembers.Remove(staff);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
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
                "Образование", "Квалификационная категория", "Аккредитация действует до",
                "Последний медосмотр", "Следующий медосмотр", "Класс СОУТ", "Дата СОУТ", "Статус")
        };
        foreach (var x in staff)
            rows.Add(CsvRow(x.FullName, x.PersonnelNumber, x.StaffCategory, x.Position, x.MedicalSpecialty,
                x.Department, x.EmploymentType, Date(x.HireDate), Date(x.TerminationDate), x.Education,
                x.QualificationCategory, Date(x.AccreditationValidUntil), Date(x.LastMedicalExamDate),
                Date(x.NextMedicalExamDate), x.SoutClass, Date(x.SoutDate), x.IsActive ? "Работает" : "Не работает"));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join("\r\n", rows))).ToArray();
        return File(bytes, "text/csv; charset=utf-8", "Sotrudniki_kliniki.csv");
    }

    private async Task LoadDepartments()
    {
        ViewBag.DepartmentOptions = await _context.Departments.AsNoTracking()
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

    private static string CsvRow(params string?[] values) =>
        string.Join(";", values.Select(value =>
        {
            var cell = value?.Replace("\r", " ").Replace("\n", " ").Trim() ?? "";
            if (cell.Length > 0 && "=+-@".Contains(cell[0])) cell = "'" + cell;
            return "\"" + cell.Replace("\"", "\"\"") + "\"";
        }));
}