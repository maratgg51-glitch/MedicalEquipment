using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
namespace MyMvcApp.Controllers;
[ApiController]
[Route("api/ai")]
public sealed class AiController(IHttpClientFactory factory) : ControllerBase
{
    private const string Model = "deepseek-r1:1.5b";
    private const string Prompt = """
    Ты — Мед AI, русскоязычный помощник по учёту, эксплуатации и документации медицинского оборудования.
    Отвечай понятно и практически. Не выдумывай нормативные акты, номера приказов, сроки и требования.
    Если точная норма неизвестна или зависит от ситуации, скажи об этом и предложи проверить актуальный официальный источник.
    Не выдавай себя за врача или юриста. Не запрашивай и не обрабатывай персональные данные пациентов.
    У тебя нет доступа к базе данных, файлам и функциям программы; отвечай только на текстовые вопросы.
    """;
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        try {
            using var response=await factory.CreateClient("LocalOllama").GetAsync("api/tags",ct);
            if(!response.IsSuccessStatusCode)return Ok(new{available=false,model=Model});
            using var doc=await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct),cancellationToken:ct);
            var names=doc.RootElement.TryGetProperty("models",out var arr)?arr.EnumerateArray().Select(x=>x.TryGetProperty("name",out var n)?n.GetString():null).ToArray():[];
            return Ok(new{available=names.Any(x=>string.Equals(x,Model,StringComparison.OrdinalIgnoreCase)),model=Model});
        } catch(HttpRequestException){return Ok(new{available=false,model=Model});}
          catch(TaskCanceledException){return Ok(new{available=false,model=Model});}
    }
    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest request,CancellationToken ct)
    {
        var text=request.Message?.Trim();
        if(string.IsNullOrWhiteSpace(text))return BadRequest(new{error="Введите сообщение."});
        if(text.Length>4000)return BadRequest(new{error="Максимальная длина сообщения — 4000 символов."});
        try {
            using var response=await factory.CreateClient("LocalOllama").PostAsJsonAsync("api/chat",new {
                model=Model,stream=false,messages=new[]{new{role="system",content=Prompt},new{role="user",content=text}}
            },ct);
            if(!response.IsSuccessStatusCode)return StatusCode(502,new{error="Локальная модель не ответила. Проверьте установку deepseek-r1:1.5b."});
            using var doc=await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct),cancellationToken:ct);
            var reply=doc.RootElement.TryGetProperty("message",out var m)&&m.TryGetProperty("content",out var c)?c.GetString():null;
            return string.IsNullOrWhiteSpace(reply)?StatusCode(502,new{error="Модель вернула пустой ответ."}):Ok(new{reply});
        } catch(HttpRequestException){return StatusCode(503,new{error="Ollama не запущена. Запустите локальную службу и установите модель deepseek-r1:1.5b."});}
          catch(TaskCanceledException) when(!ct.IsCancellationRequested){return StatusCode(504,new{error="Модель отвечает слишком долго. Попробуйте ещё раз."});}
    }
    public sealed class ChatRequest { public string? Message {get;set;} }
}