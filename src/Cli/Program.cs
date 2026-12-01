using System.Text.Json;
using Core;
using Core.Abstractions;
using Core.Dto;
using Core.Domain;
using Core.Import;
using Core.Services;
using Core.Storage;

Console.OutputEncoding = System.Text.Encoding.UTF8;

if (args.Contains("--env"))
{
    EnvironmentReport env = EnvironmentInfo.Collect();
    Console.WriteLine($"{env.OsDescription} | {env.FrameworkDescription} | {env.ReportedRid} | {env.BuildNote}");
}

// Лабораторна 5 (типовий запуск): сервісний шар + сховище. Режими: без прапорців — пам'ять, --file — JSON-файл.
// Імпорт тижня 3 запускається, якщо передано шлях до файлу, --import або --batches.
string[] lab5Flags = ["--file", "--cache", "--factory"];
bool otherMode = args.Any(a => a.StartsWith("--") && a != "--env" && !lab5Flags.Contains(a))
                 || args.Any(a => !a.StartsWith("--"));
if (!otherMode)
    return RunStore(args);

// Лабораторна 4: доменна модель.
if (args.Contains("--domain"))
    return RunDomain();
if (args.Contains("--domain-import"))
    return RunDomainImport(args.FirstOrDefault(a => !a.StartsWith("--")) ?? Path.Combine("data", "domain.json"));
if (args.Contains("--fifo"))
    return RunFifo();
if (args.Contains("--status"))
    return RunStatus();

if (args.Contains("--catalog"))
    return RunCatalog(args.FirstOrDefault(a => !a.StartsWith("--")) ?? Path.Combine("data", "catalog.csv"));

// Лабораторна 3: імпорт (--import [шлях], --batches [шлях] або просто шлях до файлу).
bool batches = args.Contains("--batches");
string[] paths = args.Where(a => !a.StartsWith("--")).ToArray();
string path = paths.Length > 0
    ? paths[0]
    : Path.Combine("data", batches ? "batches.csv" : "sample.csv");

if (!File.Exists(path))
{
    Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
    return 1;
}

if (batches)
{
    ImportResult<StockBatchDto> result = StockBatchCsvImporter.Load(path);
    Console.WriteLine($"Завантажено партій: {result.Items.Count}");
    foreach (StockBatchDto b in result.Items.Take(5))
        Console.WriteLine($"  {b.Id,-6} {b.ProductId,-6} {b.Quantity,6} {b.ArrivedOn:yyyy-MM-dd}  до {b.ExpiresOn?.ToString("yyyy-MM-dd") ?? "—"}");
    PrintErrors(result);
}
else
{
    ImportResult<ProductDto> result = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".json" => ProductJsonImporter.Load(path),
        _ => ProductCsvImporter.Load(path)
    };
    Console.WriteLine($"Завантажено товарів: {result.Items.Count}");
    foreach (ProductDto p in result.Items.Take(5))
        Console.WriteLine($"  {p.Id,-6} {p.Sku,-8} {p.Name,-26} {p.Price,9:F2} грн/{p.Unit,-3} {p.Category ?? "—"}");
    PrintErrors(result);
}

return 0;

// ===== Лабораторна 5: composition root + сценарій =====
static int RunStore(string[] args)
{
    // Composition root: ЄДИНЕ місце, де з'являються конкретні класи сховищ.
    ICatalogStore store;
    if (args.Contains("--factory"))
    {
        store = StoreFactory.Create(args);                    // дод. завдання 3: те саме через фабрику
    }
    else
    {
        bool useFile = args.Contains("--file");
        string dataPath = Path.Combine(AppContext.BaseDirectory, "data", "catalog.json");
        store = useFile
            ? new FileCatalogStore(dataPath)
            : new InMemoryCatalogStore(SampleData.Products());
        if (args.Contains("--cache"))
            store = new CachingCatalogStore(store);           // дод. завдання 1: декоратор
    }
    var service = new CatalogService(store);

    Console.WriteLine($"Сховище: {Describe(store)}");
    try
    {
        int before = service.All().Count;
        Console.WriteLine($"Записів на старті: {before}");

        // 1. Додати
        Product created = service.Add("EL-1101", "Кабель UTP cat6", "м", 14.20m, 50, "Електрика");
        Console.WriteLine($"Додано:     {created}");
        // 2. Змінити: прихід, видача, нова ціна
        service.Receive(created.Id, 25);
        service.Issue(created.Id, 30);
        service.ChangePrice(created.Id, 15.60m);
        Console.WriteLine($"Змінено:    {service.Find(created.Id)}  (прихід +25, видача -30, нова ціна)");
        // 3. Показати список
        Console.WriteLine($"Список ({service.All().Count}):");
        foreach (Product p in service.All())
            Console.WriteLine($"  {p.Id,-9} {p.Sku,-8} {p.Name,-24} {p.Quantity,5} {p.Unit,-5} {p.Price,9:F2} грн");
        // 4. Знайти за id
        Console.WriteLine($"Пошук P-007: {service.Find("P-007")?.ToString() ?? "не знайдено"}");
        Console.WriteLine($"Пошук X-404: {service.Find("X-404")?.ToString() ?? "не знайдено"}");
        // Дод. завдання 2: пошук з довільною умовою Func<Product, bool>
        IReadOnlyList<Product> low = service.Find(p => p.Quantity < 10);
        Console.WriteLine($"Залишок < 10: {(low.Count == 0 ? "—" : string.Join(", ", low.Select(p => $"{p.Sku} ({p.Quantity})")))}");

        // Сценарій відмови: виняток перехоплено, користувач бачить зрозумілий текст.
        Console.WriteLine("Сценарій відмови:");
        TryStore("дубль id", () => service.Add("EL-1102", "Кабель UTP cat5e", "м", 11m, id: created.Id));
        TryStore("прихід для неіснуючого id", () => service.Receive("X-404", 10));
        TryStore("видача понад залишок", () => service.Issue(created.Id, 1000));

        if (store is CachingCatalogStore cache)
            Console.WriteLine($"Кеш: влучань {cache.Hits}, звернень до {cache.InnerName}: {cache.Misses}");
        if (store is FileCatalogStore file)
            Console.WriteLine($"Файл: {file.FilePath}");
        return 0;
    }
    catch (JsonException ex)
    {
        Console.WriteLine($"Помилка: файл сховища пошкоджений або в старому форматі ({ex.Message}). Видаліть data/catalog.json.");
        return 1;
    }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
    {
        Console.WriteLine($"Помилка: {ex.Message}");
        return 1;
    }
}

static string Describe(ICatalogStore store) =>
    store is CachingCatalogStore c ? $"{store.GetType().Name} -> {c.InnerName}" : store.GetType().Name;

static void TryStore(string title, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  {title}: операція НЕ відхилена!");
    }
    catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
    {
        Console.WriteLine($"  {title}: помилка — {ex.Message}");
    }
}

// Додаткове завдання 2: різнорідний файл (P — товари, B — партії).
static int RunCatalog(string path)
{
    if (!File.Exists(path))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
        return 1;
    }

    CatalogImportResult result = CatalogCsvImporter.Load(path);
    Console.WriteLine($"Товарів: {result.Products.Count}");
    foreach (ProductDto p in result.Products)
        Console.WriteLine($"  {p.Id,-6} {p.Sku,-8} {p.Name,-26} {p.Price,9:F2} грн/{p.Unit,-3} {p.Category ?? "—"}");
    Console.WriteLine($"Партій: {result.Batches.Count}");
    foreach (StockBatchDto b in result.Batches)
        Console.WriteLine($"  {b.Id,-6} {b.ProductId,-6} {b.Quantity,6} {b.ArrivedOn:yyyy-MM-dd}  до {b.ExpiresOn?.ToString("yyyy-MM-dd") ?? "—"}");
    if (result.Errors.Count > 0)
    {
        Console.WriteLine($"Пропущено рядків: {result.Errors.Count}");
        foreach (string e in result.Errors)
            Console.WriteLine($"  ! {e}");
    }
    Console.WriteLine($"Усього: {result.Total} / товарів: {result.Products.Count} / партій: {result.Batches.Count} / пропущено: {result.Errors.Count}");
    return 0;
}

// Лабораторна 4, сценарії «успіх» і «порушення інваріантів».
static int RunDomain()
{
    Console.WriteLine("=== Сценарій 1: успіх ===");
    Product cable = Product.Create("P-001", "el-1001", "Кабель ВВГ 3x2.5", "м", 38.90m, "Електрика");
    Console.WriteLine(cable);
    cable.ChangePrice(41.50m);
    Console.WriteLine(cable);

    StockBatch batch = StockBatch.Create("B-001", "P-001", 500, new DateOnly(2026, 9, 1));
    Console.WriteLine(batch);
    batch.Accept();
    batch.Issue(120, new DateOnly(2026, 9, 15));
    Console.WriteLine(batch);

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 2: порушення інваріантів ===");
    TryDo("порожній SKU", () => Product.Create("P-002", "  ", "Пісок", "т", 10m));
    TryDo("нульова ціна", () => Product.Create("P-003", "SN-2001", "Труба PPR 20мм", "м", 0m));
    TryDo("від'ємна нова ціна", () => cable.ChangePrice(-5m));
    TryDo("партія з нульовою кількістю", () => StockBatch.Create("B-009", "P-005", 0, new DateOnly(2026, 9, 25)));
    TryDo("термін раніший за надходження", () =>
        StockBatch.Create("B-011", "P-009", 15, new DateOnly(2026, 10, 1), new DateOnly(2026, 9, 1)));
    TryDo("видача понад залишок партії", () => batch.Issue(1000, new DateOnly(2026, 9, 20)));
    TryDo("нульова видача", () => batch.Issue(0, new DateOnly(2026, 9, 20)));

    StockBatch pending = StockBatch.Create("B-002", "P-001", 40, new DateOnly(2026, 9, 3));
    TryDo("видача з неприйнятої партії", () => pending.Issue(5, new DateOnly(2026, 9, 4)));

    cable.Discontinue();
    TryDo("зміна ціни знятого з продажу товару", () => cable.ChangePrice(45m));
    TryDo("повторне зняття з продажу", cable.Discontinue);

    Console.WriteLine();
    Console.WriteLine("Стан після всіх відмов:");
    Console.WriteLine($"  {cable}");
    Console.WriteLine($"  {batch}");

    Console.WriteLine();
    Console.WriteLine("=== ToDto / FromDto ===");
    ProductDto dto = cable.ToDto();
    Console.WriteLine($"DTO:        {dto}");
    Console.WriteLine($"Відновлено: {Product.FromDto(dto)}");
    TryDo("FromDto з від'ємною ціною", () => Product.FromDto(dto with { Price = -1m }));
    TryDo("FromDto партії з нульовою кількістю", () => StockBatch.FromDto(batch.ToDto() with { Quantity = 0 }));
    return 0;
}

// Лабораторна 4, додаткове завдання 1: ImportResult<DTO> -> сутності + рядки, що не пройшли інваріанти.
static int RunDomainImport(string path)
{
    if (!File.Exists(path))
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(path)}");
        return 1;
    }

    ImportResult<ProductDto> dtos = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".json" => ProductJsonImporter.Load(path),
        _ => ProductCsvImporter.Load(path)
    };
    ImportResult<Product> products = DomainImport.ToProducts(dtos);

    Console.WriteLine($"DTO прочитано: {dtos.Items.Count}, помилок формату: {dtos.Errors.Count}");
    Console.WriteLine($"Сутностей створено: {products.Items.Count}");
    foreach (Product p in products.Items)
        Console.WriteLine($"  {p}");
    PrintErrors(products);
    return 0;
}

// Лабораторна 4, додаткове завдання 2: правило «товар + усі його партії» у сервісі (FIFO-видача).
static int RunFifo()
{
    var day = new DateOnly(2026, 10, 15);
    Product glue = Product.Create("P-020", "BL-5001", "Клей для плитки 25кг", "мішок", 289m, "Будівельні суміші");
    List<StockBatch> batches =
    [
        StockBatch.Create("B-101", "P-020", 30, new DateOnly(2026, 9, 1), new DateOnly(2026, 10, 1)),   // уже прострочена
        StockBatch.Create("B-102", "P-020", 20, new DateOnly(2026, 9, 10), new DateOnly(2027, 3, 10)),
        StockBatch.Create("B-103", "P-020", 50, new DateOnly(2026, 9, 25), new DateOnly(2027, 3, 25)),
        StockBatch.Create("B-104", "P-020", 40, new DateOnly(2026, 10, 10), new DateOnly(2027, 4, 10)),  // не прийнята
    ];
    foreach (StockBatch b in batches.Take(3))
        b.Accept();

    Console.WriteLine($"Товар: {glue}");
    Console.WriteLine($"Дата видачі: {day:yyyy-MM-dd}");
    PrintBatches(batches);
    Console.WriteLine($"Доступно до видачі: {StockService.Available(glue, batches, day)} (B-101 прострочена, B-104 не прийнята)");

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 1: видати 35 за FIFO ===");
    foreach (var (batchId, taken) in StockService.IssueFifo(glue, batches, 35, day))
        Console.WriteLine($"  з {batchId}: {taken}");
    PrintBatches(batches);

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 2: порушення правила двох сутностей ===");
    TryDo("видати 100 (більше за доступне)", () => StockService.IssueFifo(glue, batches, 100, day));
    TryDo("чужа партія у списку", () => StockService.IssueFifo(glue,
        [.. batches, StockBatch.Create("B-900", "P-001", 10, new DateOnly(2026, 9, 1))], 5, day));
    glue.Discontinue();
    TryDo("видача знятого з продажу товару", () => StockService.IssueFifo(glue, batches, 5, day));
    Console.WriteLine("Стан після відмов (жодна партія не змінилась):");
    PrintBatches(batches);
    return 0;
}

// Лабораторна 4, додаткове завдання 3: enum-стан партії і таблиця допустимих переходів.
static int RunStatus()
{
    BatchStatus[] statuses = Enum.GetValues<BatchStatus>();
    Console.WriteLine("=== Допустимі переходи (рядок -> стовпець) ===");
    Console.WriteLine($"{"",-11}" + string.Concat(statuses.Select(s => $"{s,-11}")));
    foreach (BatchStatus from in statuses)
        Console.WriteLine($"{from,-11}" + string.Concat(statuses.Select(to => $"{(StockBatch.CanTransition(from, to) ? "+" : "-"),-11}")));

    var day = new DateOnly(2026, 10, 1);
    Console.WriteLine();
    Console.WriteLine("=== Сценарій 1: Pending -> Accepted -> Depleted ===");
    StockBatch batch = StockBatch.Create("B-201", "P-002", 10, new DateOnly(2026, 9, 20));
    Console.WriteLine($"  {batch}");
    batch.Accept();
    Console.WriteLine($"  {batch}");
    batch.Issue(10, day);
    Console.WriteLine($"  {batch}");

    Console.WriteLine();
    Console.WriteLine("=== Сценарій 2: заборонені переходи ===");
    TryDo("видача з вичерпаної партії", () => batch.Issue(1, day));
    TryDo("списання вичерпаної партії", batch.WriteOff);
    StockBatch rejected = StockBatch.Create("B-202", "P-002", 15, new DateOnly(2026, 9, 21));
    rejected.WriteOff();
    Console.WriteLine($"  {rejected}");
    TryDo("приймання списаної партії", rejected.Accept);
    TryDo("повторне списання", rejected.WriteOff);
    StockBatch accepted = StockBatch.Create("B-203", "P-002", 5, new DateOnly(2026, 9, 22));
    accepted.Accept();
    TryDo("повторне приймання", accepted.Accept);
    return 0;
}

static void PrintBatches(IEnumerable<StockBatch> batches)
{
    foreach (StockBatch b in batches)
        Console.WriteLine($"  {b}");
}

static void TryDo(string title, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  {title}: виняток НЕ спрацював — інваріант відсутній!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  {title}: {ex.GetType().Name} — {ex.Message}");
    }
}

static void PrintErrors<T>(ImportResult<T> result)
{
    if (result.Errors.Count > 0)
    {
        Console.WriteLine($"Пропущено рядків: {result.Errors.Count}");
        foreach (string e in result.Errors)
            Console.WriteLine($"  ! {e}");
    }
    Console.WriteLine($"Усього: {result.Total} / прийнято: {result.Items.Count} / пропущено: {result.Errors.Count} / помилок: {result.ErrorPercent:F1}%");
}
