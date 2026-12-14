using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;

namespace MyMvcApp.Controllers;

public class DepartmentsController : Controller
{
    private readonly ApplicationDbContext _context;

    public DepartmentsController(ApplicationDbContext context) => _context = context;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([FromForm] string name)
    {
        var normalized = Normalize(name);
        if (normalized == null)
            return BadRequest(new { message = "Введите название подразделения." });

        if (await _context.Departments.AnyAsync(x => x.Name.ToLower() == normalized.ToLower()))
            return Conflict(new { message = "Такое подразделение уже существует." });

        var department = new Department { Name = normalized };
        _context.Departments.Add(department);
        await _context.SaveChangesAsync();
        return Json(new { id = department.Id, name = department.Name });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromForm] int id, [FromForm] string name)
    {
        var department = await _context.Departments.FindAsync(id);
        if (department == null) return NotFound(new { message = "Подразделение не найдено." });

        var normalized = Normalize(name);
        if (normalized == null)
            return BadRequest(new { message = "Введите название подразделения." });

        if (await _context.Departments.AnyAsync(x => x.Id != id && x.Name.ToLower() == normalized.ToLower()))
            return Conflict(new { message = "Такое подразделение уже существует." });

        var oldName = department.Name;
        department.Name = normalized;

        // Сохраняем связь со старыми карточками сотрудников при переименовании.
        var staff = await _context.StaffMembers.Where(x => x.Department == oldName).ToListAsync();
        foreach (var member in staff) member.Department = normalized;

        await _context.SaveChangesAsync();
        return Json(new { id = department.Id, name = department.Name, oldName });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete([FromForm] int id)
    {
        var department = await _context.Departments.FindAsync(id);
        if (department == null) return NotFound(new { message = "Подразделение не найдено." });

        if (await _context.StaffMembers.AnyAsync(x => x.Department == department.Name))
            return Conflict(new { message = "Нельзя удалить подразделение: оно указано в карточках сотрудников. Сначала назначьте им другое подразделение." });

        _context.Departments.Remove(department);
        await _context.SaveChangesAsync();
        return Json(new { id });
    }

    private static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var result = value.Trim();
        return result.Length <= 150 ? result : null;
    }
}
