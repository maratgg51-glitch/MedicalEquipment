using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;

namespace MyMvcApp.Controllers;

[ApiController]
[Route("api/ai")]
public sealed class AiController(IHttpClientFactory factory, ApplicationDbContext db) : ControllerBase
{
    private const string Model = "deepseek-r1:1.5b";
    private const string Prompt = """
    Ты — Мед AI, русскоязычный помощник по учёту, эксплуатации и документации медицинского оборудования.
    Ты получаешь контекст из локальной базы программы. Используй его как фактические данные; не придумывай отсутствующие поля.
    Если данных нет или запись не найдена, прямо скажи об этом. Не раскрывай пути к файлам.
    Не выдумывай нормативные акты, номера приказов, сроки и требования. Для правовых выводов указывай, что нужно сверить актуальную редакцию официального источника.
    Автоматическая проверка в программе выявляет пробелы в карточках и контрольные даты, но не является юридическим заключением и не подтверждает полное соответствие законодательству.
    Не выдавай себя за врача или юриста. Не запрашивай и не обрабатывай персональные данные пациентов.
    Не изменяй записи и не утверждай, что что-либо сохранено: доступ на изменение должен проходить через отдельное подтверждение пользователя.
    Отвечай на русском языке, понятно и практически.
    """;

    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        try {
            using var response = await factory.CreateClient("LocalOllama").GetAsync("api/tags", ct);
            if (!response.IsSuccessStatusCode) return Ok(new { available = false, model = Model, databaseAccess = true });
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var names = doc.RootElement.TryGetProperty("models", out var arr)
                ? arr.EnumerateArray().Select(x => x.TryGetProperty("name", out var n) ? n.GetString() : null).ToArray()
                : [];
            return Ok(new { available = names.Any(x => string.Equals(x, Model, StringComparison.OrdinalIgnoreCase)), model = Model, databaseAccess = true });
        } catch (HttpRequestException) { return Ok(new { available = false, model = Model, databaseAccess = true }); }
          catch (TaskCanceledException) { return Ok(new { available = false, model = Model, databaseAccess = true }); }
    }

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest request, CancellationToken ct)
    {
        var message = request.Message?.Trim();
        if (string.IsNullOrWhiteSpace(message)) return BadRequest(new { error = "Введите сообщение." });
        if (message.Length > 4000) return BadRequest(new { error = "Максимальная длина сообщения — 4000 символов." });

        try {
            var context = await BuildDataContextAsync(message, ct);
            var userContent = string.IsNullOrWhiteSpace(context) ? message : $"Вопрос пользователя:\n{message}\n\nПроверенные данные из базы MedicalEquipment (JSON):\n{context}";
            using var response = await factory.CreateClient("LocalOllama").PostAsJsonAsync("api/chat", new {
                model = Model, stream = false,
                messages = new[] { new { role = "system", content = Prompt }, new { role = "user", content = userContent } }
            }, ct);
            if (!response.IsSuccessStatusCode) return StatusCode(502, new { error = "Локальная модель не ответила. Проверьте установку deepseek-r1:1.5b." });
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var reply = doc.RootElement.TryGetProperty("message", out var m) && m.TryGetProperty("content", out var c) ? c.GetString() : null;
            return string.IsNullOrWhiteSpace(reply) ? StatusCode(502, new { error = "Модель вернула пустой ответ." }) : Ok(new { reply, databaseContextUsed = !string.IsNullOrWhiteSpace(context) });
        } catch (HttpRequestException) { return StatusCode(503, new { error = "Ollama не запущена. Запустите локальную службу и установите модель deepseek-r1:1.5b." }); }
          catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return StatusCode(504, new { error = "Модель отвечает слишком долго. Попробуйте ещё раз." }); }
    }

    private async Task<string?> BuildDataContextAsync(string message, CancellationToken ct)
    {
        var wantsEquipment = Regex.IsMatch(message, "оборуд|аппарат|издел|инвентар|серийн|регистрац|договор|техническ|обслуживан|планов.*то|провер", RegexOptions.IgnoreCase);
        var wantsStaff = Regex.IsMatch(message, "сотруд|работник|персонал|аккредитац|медосмотр|соут|должност|специалист", RegexOptions.IgnoreCase);
        var wantsCompliance = Regex.IsMatch(message, "соответств|закон|законодатель|росздравнадзор|провер|нарушен|требован", RegexOptions.IgnoreCase);
        if (!wantsEquipment && !wantsStaff) return null;

        var stopWords = new HashSet<string>(new[] {
            "оборудование", "оборудования", "оборудованию", "аппарат", "аппарата", "аппаратом",
            "изделие", "изделия", "сотрудник", "сотрудника", "сотрудники", "сотрудников", "сотрудникам", "работник", "работника", "работники", "персонал", "персонала",
            "покажи", "найди", "найти", "какой", "какая", "какие", "есть", "меня", "программа",
            "пожалуйста", "проверить", "проверь", "соответствие", "законодательству",
            "карточка", "карточку", "данные", "сведения", "статус", "список", "все", "всё",
            "договор", "договора", "то", "техническое", "обслуживание", "обслуживанием", "просроченный", "просроченным", "истекает", "срок"
        }, StringComparer.OrdinalIgnoreCase);
        var searchTerm = Regex.Matches(message, @"[\p{L}\p{N}-]{3,}")
            .Select(x => x.Value)
            .Where(x => !stopWords.Contains(x))
            .LastOrDefault();

        var data = new Dictionary<string, object>();
        if (wantsEquipment)
        {
            var q = db.MedicalEquipments.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(searchTerm))
                q = q.Where(x => x.Name.Contains(searchTerm)
                    || (x.InventoryNumber != null && x.InventoryNumber.Contains(searchTerm))
                    || (x.SerialNumber != null && x.SerialNumber.Contains(searchTerm))
                    || (x.RegistrationNumber != null && x.RegistrationNumber.Contains(searchTerm))
                    || (x.Manufacturer != null && x.Manufacturer.Contains(searchTerm))
                    || (x.Model != null && x.Model.Contains(searchTerm)));
            var items = await q.OrderBy(x => x.Name).Take(20)
                .Select(x => new { x.Id, x.Name, x.InventoryNumber, x.RegistrationNumber, x.SerialNumber,
                    x.Manufacturer, x.Model, x.Location, x.ResponsiblePerson, x.IsActive,
                    x.NextMaintenanceDate, x.MaintenanceOrganization, x.MaintenanceContractNumber,
                    x.MaintenanceContractValidUntil }).ToListAsync(ct);
            data["equipment"] = items;
        }
        if (wantsStaff)
        {
            var q = db.StaffMembers.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(searchTerm))
                q = q.Where(x => x.FullName.Contains(searchTerm)
                    || (x.PersonnelNumber != null && x.PersonnelNumber.Contains(searchTerm))
                    || (x.Position != null && x.Position.Contains(searchTerm))
                    || (x.Department != null && x.Department.Contains(searchTerm)));
            var items = await q.OrderBy(x => x.FullName).Take(20)
                .Select(x => new { x.Id, x.FullName, x.PersonnelNumber, x.Position, x.MedicalSpecialty,
                    x.Department, x.IsActive, x.AccreditationNumber, x.AccreditationValidUntil,
                    x.NextMedicalExamDate, x.SoutClass }).ToListAsync(ct);
            data["staff"] = items;
        }
        if (wantsCompliance)
        {
            var equipment = await db.MedicalEquipments.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
            var findings = new List<string>();
            foreach (var x in equipment)
            {
                if (string.IsNullOrWhiteSpace(x.RegistrationNumber)) findings.Add($"{x.Name} (ID {x.Id}): не заполнен номер РУ.");
                if (!x.NextMaintenanceDate.HasValue) findings.Add($"{x.Name} (ID {x.Id}): не указана дата планового ТО.");
                else if (x.NextMaintenanceDate.Value.Date < DateTime.Today) findings.Add($"{x.Name} (ID {x.Id}): дата планового ТО прошла.");
                if (string.IsNullOrWhiteSpace(x.MaintenanceContractNumber)) findings.Add($"{x.Name} (ID {x.Id}): не указан договор ТО.");
                if (x.MaintenanceContractValidUntil.HasValue && x.MaintenanceContractValidUntil.Value.Date < DateTime.Today) findings.Add($"{x.Name} (ID {x.Id}): срок договора ТО истёк.");
                if (string.IsNullOrWhiteSpace(x.ManualFilePath)) findings.Add($"{x.Name} (ID {x.Id}): не прикреплено руководство по эксплуатации.");
            }
            data["preliminaryDataChecks"] = new { activeEquipmentCount = equipment.Count, findings };
        }
        return JsonSerializer.Serialize(data);
    }

    public sealed class ChatRequest { public string? Message { get; set; } }
}
