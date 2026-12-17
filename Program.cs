using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using MyMvcApp.Data;
using MyMvcApp.Desktop;
using MyMvcApp.Models;
using WinForms = System.Windows.Forms;

namespace MyMvcApp;

// =====================================================================
// Десктоп-приложение для запуска с флешки (Windows 10/11, без установки).
// Внутри — ASP.NET Core MVC на 127.0.0.1, снаружи — окно WinForms с WebView2.
// Все данные — в папке UserData рядом с exe и переезжают вместе с ней.
// Закрыть окно = выйти из программы.
// =====================================================================
static class Program
{
    public const string AppTitle = "Медоборудование";

    [STAThread] // WebView2 и WinForms требуют STA-поток
    static int Main(string[] args)
    {
        WinForms.Application.SetHighDpiMode(WinForms.HighDpiMode.PerMonitorV2);
        WinForms.Application.EnableVisualStyles();
        WinForms.Application.SetCompatibleTextRenderingDefault(false);

        var paths = AppPaths.FromBaseDirectory(AppContext.BaseDirectory);
        ErrorReporter.LogDirectory = paths.LogsDirectory;

        WinForms.Application.SetUnhandledExceptionMode(WinForms.UnhandledExceptionMode.CatchException);
        WinForms.Application.ThreadException += (_, e) => ErrorReporter.Show("Непредвиденная ошибка", e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ErrorReporter.Show("Критическая ошибка", e.ExceptionObject as Exception);

        try
        {
            paths.EnsureCreated();

            // ---- Один экземпляр на одну папку: вторая копия просто поднимает окно первой ----
            using var mutex = new Mutex(initiallyOwned: true, paths.InstanceName + "_mutex", out var isFirstInstance);
            if (!isFirstInstance)
            {
                SingleInstance.ActivateExisting(paths.InstanceName);
                return 0;
            }

            // ---- WebView2: встроенный в Windows или Fixed Version из папки WebView2Runtime рядом с exe ----
            var browserFolder = WebViewRuntime.FindFixedRuntime(AppContext.BaseDirectory);
            if (!WebViewRuntime.IsAvailable(browserFolder))
            {
                ErrorReporter.ShowWarning(WebViewRuntime.NotFoundMessage);
                return 2;
            }

            using var app = BuildWebApp(args, paths);

            // ---- Бэкап перед миграцией, затем миграция ----
            DatabaseMaintenance.Backup(paths, keep: 10);
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.Database.Migrate();
                SeedDemoStaffIfEmpty(db);
                SeedDepartmentDirectory(db);
            }

            app.StartAsync().GetAwaiter().GetResult();
            var address = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!.Addresses.First();

            using (var form = new MainForm(AppTitle, address, browserFolder, paths.WebViewDirectory,
                       devTools: app.Environment.IsDevelopment()))
            using (SingleInstance.ListenForActivation(paths.InstanceName, form))
            {
                WinForms.Application.Run(form);
            }

            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            app.StopAsync(stopTimeout.Token).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            ErrorReporter.Show("Не удалось запустить программу", ex);
            return 1;
        }
    }

    // Демонстрационные сотрудники добавляются один раз и только в пустую базу.
    // Если в базе уже есть хотя бы один сотрудник, реальные данные не затрагиваются.
    private static void SeedDemoStaffIfEmpty(ApplicationDbContext db)
    {
        if (db.StaffMembers.Any())
            return;

        var demo = new[]
        {
            new StaffMember
            {
                FullName = "Иванов Алексей Сергеевич", PersonnelNumber = "DEMO-001",
                StaffCategory = "Врач", Position = "Врач-рентгенолог", MedicalSpecialty = "Рентгенология",
                Department = "Кабинет рентгенодиагностики", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2021, 3, 15), Education = "Высшее медицинское образование",
                QualificationCategory = "Первая категория", AccreditationValidUntil = new DateTime(2028, 3, 15),
                LastMedicalExamDate = new DateTime(2026, 4, 10), NextMedicalExamDate = new DateTime(2027, 4, 10),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Петрова Мария Андреевна", PersonnelNumber = "DEMO-002",
                StaffCategory = "Врач", Position = "Врач ультразвуковой диагностики", MedicalSpecialty = "Ультразвуковая диагностика",
                Department = "Кабинет УЗИ", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2022, 8, 1), Education = "Высшее медицинское образование",
                QualificationCategory = "Высшая категория", AccreditationValidUntil = new DateTime(2029, 8, 1),
                LastMedicalExamDate = new DateTime(2026, 5, 12), NextMedicalExamDate = new DateTime(2027, 5, 12),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Сидоров Дмитрий Олегович", PersonnelNumber = "DEMO-003",
                StaffCategory = "Врач", Position = "Врач функциональной диагностики", MedicalSpecialty = "Функциональная диагностика",
                Department = "Отделение функциональной диагностики", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2020, 11, 10), Education = "Высшее медицинское образование",
                QualificationCategory = "Первая категория", AccreditationValidUntil = new DateTime(2027, 11, 10),
                LastMedicalExamDate = new DateTime(2026, 2, 18), NextMedicalExamDate = new DateTime(2027, 2, 18),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Кузнецова Елена Викторовна", PersonnelNumber = "DEMO-004",
                StaffCategory = "Средний медицинский персонал", Position = "Медицинская сестра", MedicalSpecialty = "Сестринское дело",
                Department = "Процедурный кабинет", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2023, 1, 9), Education = "Среднее профессиональное медицинское образование",
                AccreditationValidUntil = new DateTime(2028, 1, 9),
                LastMedicalExamDate = new DateTime(2026, 3, 5), NextMedicalExamDate = new DateTime(2027, 3, 5),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Смирнова Ольга Павловна", PersonnelNumber = "DEMO-005",
                StaffCategory = "Средний медицинский персонал", Position = "Рентгенолаборант", MedicalSpecialty = "Рентгенология",
                Department = "Кабинет рентгенодиагностики", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2022, 4, 18), Education = "Среднее профессиональное медицинское образование",
                AccreditationValidUntil = new DateTime(2027, 4, 18),
                LastMedicalExamDate = new DateTime(2026, 7, 2), NextMedicalExamDate = new DateTime(2027, 7, 2),
                SoutClass = "3.2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Волкова Наталья Игоревна", PersonnelNumber = "DEMO-006",
                StaffCategory = "Средний медицинский персонал", Position = "Медицинская сестра", MedicalSpecialty = "Сестринское дело",
                Department = "Отделение функциональной диагностики", EmploymentType = "Внутреннее совместительство",
                HireDate = new DateTime(2024, 2, 12), Education = "Среднее профессиональное медицинское образование",
                AccreditationValidUntil = new DateTime(2029, 2, 12),
                LastMedicalExamDate = new DateTime(2026, 1, 20), NextMedicalExamDate = new DateTime(2027, 1, 20),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Морозова Ирина Алексеевна", PersonnelNumber = "DEMO-007",
                StaffCategory = "Административный персонал", Position = "Администратор диагностического центра",
                Department = "Регистратура", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2021, 9, 6), Education = "Среднее профессиональное образование",
                LastMedicalExamDate = new DateTime(2026, 9, 1), NextMedicalExamDate = new DateTime(2027, 9, 1),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            },
            new StaffMember
            {
                FullName = "Фёдоров Андрей Николаевич", PersonnelNumber = "DEMO-008",
                StaffCategory = "Прочий персонал", Position = "Инженер по медицинскому оборудованию",
                Department = "Техническая служба", EmploymentType = "Трудовой договор",
                HireDate = new DateTime(2023, 6, 1), Education = "Высшее техническое образование",
                LastMedicalExamDate = new DateTime(2026, 6, 15), NextMedicalExamDate = new DateTime(2027, 6, 15),
                SoutClass = "2", SoutDate = new DateTime(2024, 6, 20), IsActive = true,
                Notes = "ДЕМО-ДАННЫЕ. Вымышленный сотрудник для проверки программы."
            }
        };

        db.StaffMembers.AddRange(demo);
        db.SaveChanges();
    }

    // Синхронизируем подразделения старых и демонстрационных карточек со справочником.
    private static void SeedDepartmentDirectory(ApplicationDbContext db)
    {
        var known = db.Departments.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var names = db.StaffMembers
            .Where(x => x.Department != null && x.Department.Trim() != "")
            .Select(x => x.Department!)
            .Distinct()
            .ToList();

        foreach (var name in names)
        {
            var normalized = name.Trim();
            if (normalized.Length > 150 || !known.Add(normalized)) continue;
            db.Departments.Add(new Department { Name = normalized });
        }

        db.SaveChanges();
    }

    private static WebApplication BuildWebApp(string[] args, AppPaths paths)
    {
        var isDev = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development",
            StringComparison.OrdinalIgnoreCase);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // В portable-режиме wwwroot и конфиги ищем рядом с exe, а не в текущей папке
            ContentRootPath = isDev ? null : AppContext.BaseDirectory,
        });

        // Только localhost и свободный порт: нет запроса брандмауэра, прав админа и конфликтов портов
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        builder.Services.AddControllersWithViews();
        builder.Services.AddSingleton(paths); // пути UserData — в контроллеры через DI
        // Необязательный AI-клиент обращается только к локальной службе Ollama.
        builder.Services.AddHttpClient("LocalOllama", client =>
        {
            client.BaseAddress = new Uri("http://127.0.0.1:11434/");
            client.Timeout = TimeSpan.FromSeconds(90);
        });

        builder.Services.AddDbContext<ApplicationDbContext>(options => options
            .UseSqlite(paths.ConnectionString)
            .AddInterceptors(new UnicodeCaseInterceptor()));

        // Ключи (antiforgery) — на флешке, без DPAPI: DPAPI привязан к пользователю Windows,
        // на другом ПК ключи не расшифруются. Заодно не оставляем следов в профиле пользователя.
        builder.Services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(paths.KeysDirectory))
            .SetApplicationName("MedicalEquipment");

        var app = builder.Build();

        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            // HTTPS/HSTS намеренно отключены: трафик не покидает 127.0.0.1
        }

        var ru = new CultureInfo("ru-RU");
        app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(ru),
            SupportedCultures = [ru],
            SupportedUICultures = [ru],
        });

        app.UseRouting();
        app.UseAuthorization();

        app.MapStaticAssets();

        // Документы (РЭ, сертификаты) лежат в UserData/docs и открываются по ссылке /docs/<файл>
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(paths.DocsDirectory),
            RequestPath = "/docs",
        });

        app.MapControllerRoute(
                name: "default",
                pattern: "{controller=MedicalEquipment}/{action=Index}/{id?}")
            .WithStaticAssets();

        return app;
    }
}
