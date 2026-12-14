using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;
namespace MyMvcApp.Controllers;
public class DepartmentsController : Controller
{
 private const long MaxPolicyFileSize=20*1024*1024;
 private static readonly HashSet<string> AllowedPolicyExtensions=new(StringComparer.OrdinalIgnoreCase){".pdf",".doc",".docx",".jpg",".jpeg",".png"};
 private readonly ApplicationDbContext _context; private readonly AppPaths _paths;
 public DepartmentsController(ApplicationDbContext context,AppPaths paths){_context=context;_paths=paths;}
 public async Task<IActionResult> Index()=>View(await _context.Departments.AsNoTracking().Include(x=>x.Rooms).OrderBy(x=>x.Name).ToListAsync());
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> Create([FromForm]string name){var n=Normalize(name);if(n==null)return BadRequest(new{message="Введите название подразделения."});if(await _context.Departments.AnyAsync(x=>x.Name.ToLower()==n.ToLower()))return Conflict(new{message="Такое подразделение уже существует."});var d=new Department{Name=n};_context.Departments.Add(d);await _context.SaveChangesAsync();return Json(new{id=d.Id,name=d.Name});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> Edit([FromForm]int id,[FromForm]string name){var d=await _context.Departments.FindAsync(id);if(d==null)return NotFound(new{message="Подразделение не найдено."});var n=Normalize(name);if(n==null)return BadRequest(new{message="Введите название подразделения."});if(await _context.Departments.AnyAsync(x=>x.Id!=id&&x.Name.ToLower()==n.ToLower()))return Conflict(new{message="Такое подразделение уже существует."});var old=d.Name;d.Name=n;var staff=await _context.StaffMembers.Where(x=>x.Department==old).ToListAsync();foreach(var s in staff)s.Department=n;await _context.SaveChangesAsync();return Json(new{id=d.Id,name=d.Name,oldName=old});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> Delete([FromForm]int id){var d=await _context.Departments.FindAsync(id);if(d==null)return NotFound(new{message="Подразделение не найдено."});if(await _context.StaffMembers.AnyAsync(x=>x.Department==d.Name))return Conflict(new{message="Нельзя удалить подразделение: оно указано в карточках сотрудников."});var p=d.PolicyFilePath;_context.Departments.Remove(d);await _context.SaveChangesAsync();DeleteStoredFile(p);return Json(new{id});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> CreateRoom([FromForm]int departmentId,[FromForm]string name){if(!await _context.Departments.AnyAsync(x=>x.Id==departmentId))return NotFound(new{message="Подразделение не найдено."});var n=NormalizeRoom(name);if(n==null)return BadRequest(new{message="Введите название кабинета."});if(await _context.DepartmentRooms.AnyAsync(x=>x.DepartmentId==departmentId&&x.Name.ToLower()==n.ToLower()))return Conflict(new{message="Такой кабинет уже есть в подразделении."});var r=new DepartmentRoom{DepartmentId=departmentId,Name=n};_context.DepartmentRooms.Add(r);await _context.SaveChangesAsync();return Json(new{id=r.Id,departmentId,name=r.Name});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> EditRoom([FromForm]int id,[FromForm]string name){var r=await _context.DepartmentRooms.FindAsync(id);if(r==null)return NotFound(new{message="Кабинет не найден."});var n=NormalizeRoom(name);if(n==null)return BadRequest(new{message="Введите название кабинета."});if(await _context.DepartmentRooms.AnyAsync(x=>x.Id!=id&&x.DepartmentId==r.DepartmentId&&x.Name.ToLower()==n.ToLower()))return Conflict(new{message="Такой кабинет уже есть в подразделении."});r.Name=n;await _context.SaveChangesAsync();return Json(new{id=r.Id,departmentId=r.DepartmentId,name=r.Name});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> DeleteRoom([FromForm]int id){var r=await _context.DepartmentRooms.FindAsync(id);if(r==null)return NotFound(new{message="Кабинет не найден."});_context.DepartmentRooms.Remove(r);await _context.SaveChangesAsync();return Json(new{id});}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> UploadPolicy(int departmentId,IFormFile? policyFile){var d=await _context.Departments.FindAsync(departmentId);if(d==null)return NotFound();if(policyFile==null||policyFile.Length==0)return BadRequest("Выберите файл положения.");var ext=Path.GetExtension(Path.GetFileName(policyFile.FileName));if(!AllowedPolicyExtensions.Contains(ext))return BadRequest("Разрешены PDF, DOC, DOCX, JPG, JPEG и PNG.");if(policyFile.Length>MaxPolicyFileSize)return BadRequest("Размер файла не должен превышать 20 МБ.");var dir=Path.Combine(_paths.DocsDirectory,"department-policies");Directory.CreateDirectory(dir);var stored=$"policy_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";var relative=$"department-policies/{stored}";await using(var stream=new FileStream(Path.Combine(dir,stored),FileMode.CreateNew,FileAccess.Write,FileShare.None))await policyFile.CopyToAsync(stream);var previous=d.PolicyFilePath;d.PolicyFilePath=relative;d.PolicyFileName=Path.GetFileName(policyFile.FileName);try{await _context.SaveChangesAsync();}catch{DeleteStoredFile(relative);throw;}DeleteStoredFile(previous);return RedirectToAction(nameof(Index));}
 [HttpPost][ValidateAntiForgeryToken]
 public async Task<IActionResult> DeletePolicy(int departmentId){var d=await _context.Departments.FindAsync(departmentId);if(d==null)return NotFound();var p=d.PolicyFilePath;d.PolicyFilePath=null;d.PolicyFileName=null;await _context.SaveChangesAsync();DeleteStoredFile(p);return RedirectToAction(nameof(Index));}
 private static string? Normalize(string? v)=>string.IsNullOrWhiteSpace(v)||v.Trim().Length>150?null:v.Trim();
 private static string? NormalizeRoom(string? v)=>string.IsNullOrWhiteSpace(v)||v.Trim().Length>200?null:v.Trim();
 private void DeleteStoredFile(string? p){if(string.IsNullOrWhiteSpace(p))return;var root=Path.GetFullPath(_paths.DocsDirectory)+Path.DirectorySeparatorChar;var full=Path.GetFullPath(Path.Combine(root,p));if(!full.StartsWith(root,StringComparison.OrdinalIgnoreCase))return;try{if(System.IO.File.Exists(full))System.IO.File.Delete(full);}catch{}}
}