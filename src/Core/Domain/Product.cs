using Core.Dto;

namespace Core.Domain;

// Товар каталогу. Створюється лише через Create, змінюється лише методами з бізнес-назвами.
public sealed class Product
{
    private decimal _price;
    private int _quantity;

    public string Id { get; }
    public string Sku { get; }
    public string Name { get; }
    public string Unit { get; }
    public string? Category { get; }
    public decimal Price => _price;
    // Загальний залишок товару на складі (тиждень 5: змінюють Receive / Issue сервісу).
    public int Quantity => _quantity;
    public bool IsDiscontinued { get; private set; }

    private Product(string id, string sku, string name, string unit, decimal price, string? category, int quantity)
    {
        _quantity = quantity;
        Id = id;
        Sku = sku;
        Name = name;
        Unit = unit;
        _price = price;
        Category = category;
    }

    // Єдиний спосіб створити товар: усі перевірки до виклику конструктора.
    public static Product Create(string id, string sku, string name, string unit, decimal price,
        string? category = null, int quantity = 0)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Ідентифікатор товару обов'язковий", nameof(id));
        if (string.IsNullOrWhiteSpace(sku))
            throw new ArgumentException("SKU не може бути порожнім", nameof(sku));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Назва товару не може бути порожньою", nameof(name));
        if (string.IsNullOrWhiteSpace(unit))
            throw new ArgumentException("Одиниця виміру обов'язкова", nameof(unit));
        if (price <= 0)
            throw new ArgumentOutOfRangeException(nameof(price), price, "Ціна має бути більшою за нуль");
        if (quantity < 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Залишок не може бути від'ємним");

        return new Product(id.Trim(), sku.Trim().ToUpperInvariant(), name.Trim(), unit.Trim(), price,
            string.IsNullOrWhiteSpace(category) ? null : category.Trim(), quantity);
    }

    public void ChangePrice(decimal newPrice)
    {
        if (newPrice <= 0)
            throw new ArgumentOutOfRangeException(nameof(newPrice), newPrice, "Ціна має бути більшою за нуль");
        if (IsDiscontinued)
            throw new InvalidOperationException($"Товар {Sku} знято з продажу: змінити ціну не можна");
        _price = newPrice;
    }

    // Прихід на склад.
    public void RegisterArrival(int amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Кількість приходу має бути більшою за нуль");
        if (IsDiscontinued)
            throw new InvalidOperationException($"Товар {Sku} знято з продажу: прихід заборонено");
        _quantity += amount;
    }

    // Видача зі складу: не більше, ніж є.
    public void Issue(int amount)
    {
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Кількість видачі має бути більшою за нуль");
        if (amount > _quantity)
            throw new InvalidOperationException($"Не можна видати {amount} {Unit} товару {Sku}: на складі {_quantity}");
        _quantity -= amount;
    }

    public void Discontinue()
    {
        if (IsDiscontinued)
            throw new InvalidOperationException($"Товар {Sku} уже знято з продажу");
        IsDiscontinued = true;
    }

    // Мапінг у формат тижня 3 і назад; FromDto проходить ті самі перевірки, що й Create.
    public ProductDto ToDto() => new(Id, Sku, Name, Unit, Price, Category, Quantity, IsDiscontinued);

    public static Product FromDto(ProductDto dto)
    {
        Product product = Create(dto.Id, dto.Sku, dto.Name, dto.Unit, dto.Price, dto.Category, dto.Quantity);
        if (dto.IsDiscontinued)
            product.Discontinue();
        return product;
    }

    public override string ToString() =>
        $"{Id} [{Sku}] {Name} — {Price:F2} грн/{Unit}, залишок {Quantity}{(IsDiscontinued ? " (знято з продажу)" : "")}";
}
