using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyMvcApp.Data;
using MyMvcApp.Models;

namespace MyMvcApp.Controllers
{
    public class MedicalEquipmentController : Controller
    {
        // Подпапки внутри UserData\docs
        private const string ManualsFolder = "manuals";
        private const string RegistrationDocumentsFolder = "registration-documents";
        private const string MaintenanceContractsFolder = "maintenance-contracts";
        private const string MaintenanceActsFolder = "maintenance-acts";

        private readonly ApplicationDbContext _context;
        private readonly AppPaths _paths;

        public MedicalEquipmentController(ApplicationDbContext context, AppPaths paths)
        {
            _context = context;
            _paths = paths;
        }

        // GET: MedicalEquipment
        public async Task<IActionResult> Index()
        {
            var russian = StringComparer.Create(new System.Globalization.CultureInfo("ru-RU"), ignoreCase: true);
            var equipmentList = (await _context.MedicalEquipments.AsNoTracking().ToListAsync())
                .OrderBy(e => e.Name, russian)
                .ToList();

            return View(equipmentList);
        }

        // GET: MedicalEquipment/Reports
        public async Task<IActionResult> Reports()
        {
            var equipment = await _context.MedicalEquipments
                .AsNoTracking()
                .OrderBy(e => e.Name)
                .ToListAsync();

            return View(equipment);
        }

        // Выгрузка отчётов в CSV с разделителем ';' (открывается в Excel).
        // reportType: register, maintenance или contracts.
        public async Task<IActionResult> ExportCsv(string reportType = "register")
        {
            var equipment = await _context.MedicalEquipments
                .AsNoTracking()
                .OrderBy(e => e.Name)
                .ToListAsync();

            var rows = new List<string>();
            string[] headers;

            switch (reportType.ToLowerInvariant())
            {
                case "maintenance":
                    headers = ["Инвентарный номер", "Наименование", "Тип/вид", "Кабинет",
                        "Ответственный", "Последнее ТО", "Плановое ТО", "Статус ТО",
                        "Организация ТО", "Примечания по ТО"];
                    foreach (var item in equipment)
                    {
                        var status = !item.NextMaintenanceDate.HasValue ? "Не назначено"
                            : item.NextMaintenanceDate.Value.Date < DateTime.Today ? "Просрочено"
                            : item.NextMaintenanceDate.Value.Date <= DateTime.Today.AddDays(30) ? "В ближайшие 30 дней"
                            : "Запланировано";
                        rows.Add(CsvRow(item.InventoryNumber, item.Name, item.InventoryType, item.Location,
                            item.ResponsiblePerson, CsvDate(item.LastMaintenanceDate), CsvDate(item.NextMaintenanceDate),
                            status, item.MaintenanceOrganization, item.MaintenanceNotes));
                    }
                    break;

                case "contracts":
                    headers = ["Инвентарный номер", "Наименование", "Организация ТО", "Номер лицензии организации ТО",
                        "Номер договора", "Действует с", "Действует до", "Статус договора"];
                    foreach (var item in equipment.Where(e => !string.IsNullOrWhiteSpace(e.MaintenanceContractNumber)
                        || !string.IsNullOrWhiteSpace(e.MaintenanceOrganization)
                        || e.MaintenanceContractValidFrom.HasValue
                        || e.MaintenanceContractValidUntil.HasValue
                        || !string.IsNullOrWhiteSpace(e.MaintenanceOrganizationLicenseNumber)))
                    {
                        var status = !item.MaintenanceContractValidUntil.HasValue ? "Срок не указан"
                            : item.MaintenanceContractValidUntil.Value.Date < DateTime.Today ? "Истёк"
                            : item.MaintenanceContractValidUntil.Value.Date <= DateTime.Today.AddDays(30) ? "Истекает в ближайшие 30 дней"
                            : "Действует";
                        rows.Add(CsvRow(item.InventoryNumber, item.Name, item.MaintenanceOrganization,
                            item.MaintenanceOrganizationLicenseNumber, item.MaintenanceContractNumber,
                            CsvDate(item.MaintenanceContractValidFrom), CsvDate(item.MaintenanceContractValidUntil), status));
                    }
                    break;

                case "register":
                    headers = ["Наименование", "Тип/вид", "Инвентарный номер", "Номер РУ",
                        "Заводской номер", "Штрихкод", "Производитель", "Модель", "Страна производства",
                        "Класс риска", "Код ОКОФ", "Дата выпуска", "Дата ввода в эксплуатацию",
                        "Дата списания", "Кабинет", "Ответственный", "Последнее ТО", "Плановое ТО",
                        "Организация ТО", "Номер лицензии организации ТО", "Номер договора ТО",
                        "Начало договора ТО", "Срок договора ТО", "Комплектующие",
                        "В эксплуатации", "Примечания"];
                    foreach (var item in equipment)
                    {
                        rows.Add(CsvRow(item.Name, item.InventoryType, item.InventoryNumber, item.RegistrationNumber,
                            item.SerialNumber, item.Barcode, item.Manufacturer, item.Model, item.CountryOfOrigin,
                            item.ClassRisk, item.OkofCode, CsvDate(item.ReleaseDate), CsvDate(item.CommissioningDate),
                            CsvDate(item.DecommissioningDate), item.Location, item.ResponsiblePerson,
                            CsvDate(item.LastMaintenanceDate), CsvDate(item.NextMaintenanceDate),
                            item.MaintenanceOrganization, item.MaintenanceOrganizationLicenseNumber, item.MaintenanceContractNumber,
                            CsvDate(item.MaintenanceContractValidFrom), CsvDate(item.MaintenanceContractValidUntil), item.Komplect,
                            item.IsActive ? "Да" : "Нет", item.Notes));
                    }
                    break;

                default:
                    return BadRequest("Неизвестный тип отчёта.");
            }

            var csv = string.Join("\r\n", new[] { CsvRow(headers) }.Concat(rows));
            var bytes = System.Text.Encoding.UTF8.GetPreamble()
                .Concat(System.Text.Encoding.UTF8.GetBytes(csv))
                .ToArray();

            var fileName = reportType.ToLowerInvariant() switch
            {
                "maintenance" => "Otchet_po_TO.csv",
                "contracts" => "Dogovory_TO.csv",
                _ => "Reestr_oborudovaniya.csv"
            };

            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        private static string CsvDate(DateTime? value) =>
            value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) ?? "";

        private static string CsvRow(params string?[] values) =>
            string.Join(";", values.Select(value =>
            {
                var cell = value?.Replace("\r", " ").Replace("\n", " ").Trim() ?? "";
                // Не позволяем Excel воспринимать пользовательский текст как формулу.
                if (cell.Length > 0 && "=+-@".Contains(cell[0]))
                    cell = "'" + cell;
                return "\"" + cell.Replace("\"", "\"\"") + "\"";
            }));

        // GET: MedicalEquipment/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var equipment = await _context.MedicalEquipments.FindAsync(id);
            if (equipment == null)
                return NotFound();

            ViewData["MaintenanceRecords"] = await _context.MaintenanceRecords
                .AsNoTracking()
                .Where(record => record.MedicalEquipmentId == id.Value)
                .OrderByDescending(record => record.MaintenanceDate)
                .ToListAsync();

            return View(equipment);
        }

        // История ТО для всплывающего окна в реестре оборудования.
        [HttpGet]
        public async Task<IActionResult> MaintenanceHistory(int id)
        {
            var equipment = await _context.MedicalEquipments
                .AsNoTracking()
                .FirstOrDefaultAsync(item => item.Id == id);
            if (equipment == null)
                return NotFound();

            ViewData["EquipmentName"] = equipment.Name;
            var records = await _context.MaintenanceRecords
                .AsNoTracking()
                .Where(record => record.MedicalEquipmentId == id)
                .OrderByDescending(record => record.MaintenanceDate)
                .ToListAsync();

            return PartialView("_MaintenanceHistory", records);
        }

        // POST: добавление новой записи в журнал ТО.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddMaintenanceRecord(MaintenanceRecord record)
        {
            var equipment = await _context.MedicalEquipments.FindAsync(record.MedicalEquipmentId);
            if (equipment == null)
                return NotFound();

            ModelState.Remove(nameof(record.MedicalEquipment));
            if (!ModelState.IsValid || record.MaintenanceDate == default ||
                string.IsNullOrWhiteSpace(record.ContractName))
                return RedirectToAction(nameof(Details), new { id = record.MedicalEquipmentId, tab = "maintenance" });

            record.Id = 0;
            record.ContractName = record.ContractName.Trim();
            record.ContractNumber = string.IsNullOrWhiteSpace(record.ContractNumber) ? null : record.ContractNumber.Trim();
            record.Organization = string.IsNullOrWhiteSpace(record.Organization) ? null : record.Organization.Trim();
            record.Notes = string.IsNullOrWhiteSpace(record.Notes) ? null : record.Notes.Trim();

            _context.MaintenanceRecords.Add(record);

            // Сохраняем совместимость с текущими отчётами: последнее ТО остаётся актуальным.
            if (!equipment.LastMaintenanceDate.HasValue ||
                record.MaintenanceDate.Date > equipment.LastMaintenanceDate.Value.Date)
            {
                equipment.LastMaintenanceDate = record.MaintenanceDate.Date;
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Details), new { id = record.MedicalEquipmentId, tab = "maintenance" });
        }

        // GET: MedicalEquipment/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: MedicalEquipment/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Komplect,Manufacturer,Model,CountryOfOrigin,InventoryType,RegistrationNumber,SerialNumber,InventoryNumber,Barcode,ClassRisk,OkofCode,TechnicalSpecification,ReleaseDate,CommissioningDate,DecommissioningDate,Location,ResponsiblePerson,LastMaintenanceDate,NextMaintenanceDate,MaintenanceNotes,MaintenanceOrganization,MaintenanceOrganizationLicenseNumber,MaintenanceContractNumber,MaintenanceContractValidFrom,MaintenanceContractValidUntil,IsActive,Notes")] MedicalEquipment equipment,
            IFormFile? manualFile,
            IFormFile? certificateFile,
            IFormFile? maintenanceContractFile,
            IFormFile? maintenanceActFile)
        {
            if (!string.IsNullOrWhiteSpace(equipment.InventoryNumber))
            {
                equipment.InventoryNumber = equipment.InventoryNumber.Trim();
                var existingNumbers = await _context.MedicalEquipments.AsNoTracking()
                    .Where(e => e.InventoryNumber != null)
                    .Select(e => e.InventoryNumber)
                    .ToListAsync();
                var inventoryNumberExists = existingNumbers.Any(number =>
                    string.Equals(number?.Trim(), equipment.InventoryNumber, StringComparison.OrdinalIgnoreCase));
                if (inventoryNumberExists)
                    ModelState.AddModelError(nameof(equipment.InventoryNumber), "Оборудование с таким инвентарным номером уже существует.");
            }

            if (!ModelState.IsValid)
                return View(equipment);

            equipment.ManualFilePath = await SaveFileAsync(manualFile, ManualsFolder);
            equipment.CertificateFilePath = await SaveFileAsync(certificateFile, RegistrationDocumentsFolder);
            equipment.MaintenanceContractFilePath = await SaveFileAsync(maintenanceContractFile, MaintenanceContractsFolder);
            equipment.MaintenanceActFilePath = await SaveFileAsync(maintenanceActFile, MaintenanceActsFolder);

            try
            {
                _context.Add(equipment);
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Запись не сохранилась — не оставляем «осиротевшие» файлы
                DeleteDocFile(equipment.ManualFilePath);
                DeleteDocFile(equipment.CertificateFilePath);
                DeleteDocFile(equipment.MaintenanceContractFilePath);
                DeleteDocFile(equipment.MaintenanceActFilePath);
                throw;
            }
            return RedirectToAction(nameof(Index));
        }

        // GET: MedicalEquipment/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var equipment = await _context.MedicalEquipments.FindAsync(id);
            if (equipment == null)
                return NotFound();

            return View(equipment);
        }

        // POST: MedicalEquipment/Edit/5
        // Пути к файлам НЕ принимаются из формы (их нет в Bind): берём текущие из базы.
        // Иначе любое сохранение без нового файла затирало бы ссылки на РЭ и сертификат.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Komplect,Manufacturer,Model,CountryOfOrigin,InventoryType,RegistrationNumber,SerialNumber,InventoryNumber,Barcode,ClassRisk,OkofCode,TechnicalSpecification,ReleaseDate,CommissioningDate,DecommissioningDate,Location,ResponsiblePerson,LastMaintenanceDate,NextMaintenanceDate,MaintenanceNotes,MaintenanceOrganization,MaintenanceOrganizationLicenseNumber,MaintenanceContractNumber,MaintenanceContractValidFrom,MaintenanceContractValidUntil,IsActive,Notes")] MedicalEquipment equipment,
            IFormFile? manualFile,
            IFormFile? certificateFile,
            IFormFile? maintenanceContractFile,
            IFormFile? maintenanceActFile)
        {
            if (id != equipment.Id)
                return NotFound();

            var stored = await _context.MedicalEquipments.AsNoTracking()
                .Where(e => e.Id == id)
                .Select(e => new
                {
                    e.ManualFilePath,
                    e.CertificateFilePath,
                    e.MaintenanceContractFilePath,
                    e.MaintenanceActFilePath
                })
                .FirstOrDefaultAsync();
            if (stored == null)
                return NotFound();

            equipment.ManualFilePath = stored.ManualFilePath;
            equipment.CertificateFilePath = stored.CertificateFilePath;
            equipment.MaintenanceContractFilePath = stored.MaintenanceContractFilePath;
            equipment.MaintenanceActFilePath = stored.MaintenanceActFilePath;

            if (!string.IsNullOrWhiteSpace(equipment.InventoryNumber))
            {
                equipment.InventoryNumber = equipment.InventoryNumber.Trim();
                var existingNumbers = await _context.MedicalEquipments.AsNoTracking()
                    .Where(e => e.Id != id && e.InventoryNumber != null)
                    .Select(e => e.InventoryNumber)
                    .ToListAsync();
                var inventoryNumberExists = existingNumbers.Any(number =>
                    string.Equals(number?.Trim(), equipment.InventoryNumber, StringComparison.OrdinalIgnoreCase));
                if (inventoryNumberExists)
                    ModelState.AddModelError(nameof(equipment.InventoryNumber), "Оборудование с таким инвентарным номером уже существует.");
            }

            if (!ModelState.IsValid)
                return View(equipment);

            var newManual = await SaveFileAsync(manualFile, ManualsFolder);
            var newCertificate = await SaveFileAsync(certificateFile, RegistrationDocumentsFolder);
            var newMaintenanceContract = await SaveFileAsync(maintenanceContractFile, MaintenanceContractsFolder);
            var newMaintenanceAct = await SaveFileAsync(maintenanceActFile, MaintenanceActsFolder);
            if (newManual != null) equipment.ManualFilePath = newManual;
            if (newCertificate != null) equipment.CertificateFilePath = newCertificate;
            if (newMaintenanceContract != null) equipment.MaintenanceContractFilePath = newMaintenanceContract;
            if (newMaintenanceAct != null) equipment.MaintenanceActFilePath = newMaintenanceAct;

            try
            {
                _context.Update(equipment);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Сохранение не удалось — убираем только что загруженные файлы, старые не трогаем
                DeleteDocFile(newManual);
                DeleteDocFile(newCertificate);
                DeleteDocFile(newMaintenanceContract);
                DeleteDocFile(newMaintenanceAct);

                if (ex is DbUpdateConcurrencyException && !MedicalEquipmentExists(equipment.Id))
                    return NotFound();
                throw;
            }

            // Старые файлы удаляем только ПОСЛЕ успешного сохранения
            if (newManual != null) DeleteDocFile(stored.ManualFilePath);
            if (newCertificate != null) DeleteDocFile(stored.CertificateFilePath);
            if (newMaintenanceContract != null) DeleteDocFile(stored.MaintenanceContractFilePath);
            if (newMaintenanceAct != null) DeleteDocFile(stored.MaintenanceActFilePath);

            return RedirectToAction(nameof(Index));
        }

        // POST: MedicalEquipment/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var equipment = await _context.MedicalEquipments.FindAsync(id);
            if (equipment == null)
                return NotFound();

            _context.MedicalEquipments.Remove(equipment);
            await _context.SaveChangesAsync();

            // Файлы удаляем после успешного удаления записи
            DeleteDocFile(equipment.ManualFilePath);
            DeleteDocFile(equipment.CertificateFilePath);
            DeleteDocFile(equipment.MaintenanceContractFilePath);
            DeleteDocFile(equipment.MaintenanceActFilePath);

            return RedirectToAction(nameof(Index));
        }

        /// <summary>
        /// Сохраняет файл в UserData\docs\{subFolder} и возвращает относительный путь
        /// с прямыми слешами (например "manuals/Паспорт_3f2a9c1d.pdf").
        /// </summary>
        private async Task<string?> SaveFileAsync(IFormFile? file, string subFolder)
        {
            if (file == null || file.Length == 0)
                return null;

            var originalName = Path.GetFileName(file.FileName);
            var baseName = Path.GetFileNameWithoutExtension(originalName);
            if (baseName.Length > 100) baseName = baseName[..100]; // длинные имена ломают пути Windows
            var suffix = Guid.NewGuid().ToString("N")[..8];        // защита от одинаковых имён
            var fileName = $"{baseName}_{suffix}{Path.GetExtension(originalName)}";

            var directory = Path.Combine(_paths.DocsDirectory, subFolder);
            Directory.CreateDirectory(directory);

            await using (var stream = new FileStream(Path.Combine(directory, fileName), FileMode.CreateNew))
            {
                await file.CopyToAsync(stream);
            }

            return $"{subFolder}/{fileName}";
        }

        /// <summary>Удаляет файл, только если он лежит внутри UserData\docs.</summary>
        private void DeleteDocFile(string? relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return;

            var docsRoot = Path.GetFullPath(_paths.DocsDirectory) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(Path.Combine(docsRoot, relativePath));
            if (!fullPath.StartsWith(docsRoot, StringComparison.OrdinalIgnoreCase) || !System.IO.File.Exists(fullPath))
                return;

            try { System.IO.File.Delete(fullPath); }
            catch { /* файл открыт в другой программе — оставляем */ }
        }

        private bool MedicalEquipmentExists(int id)
        {
            return _context.MedicalEquipments.Any(e => e.Id == id);
        }
    }
}