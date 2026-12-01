namespace Core.Dto;

// Формат даних (тиждень 3). З тижня 5 — ще й формат зберігання у data/catalog.json,
// тому додано залишок і прапорець «знято з продажу» (необов'язкові: старі CSV/JSON читаються як раніше).
public record ProductDto(
    string Id,
    string Sku,
    string Name,
    string Unit,
    decimal Price,
    string? Category = null,
    int Quantity = 0,
    bool IsDiscontinued = false);
