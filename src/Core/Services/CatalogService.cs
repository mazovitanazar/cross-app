using Core.Abstractions;
using Core.Domain;

namespace Core.Services;

// Бізнес-операції складу. Сервіс не знає слів «File» і «List»: працює лише з контрактом ICatalogStore,
// а конкретне сховище отримує ззовні через конструктор (ручний DI, composition root — Cli/Program.cs).
public sealed class CatalogService(ICatalogStore store)
{
    private readonly ICatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    // Додати товар. id не передали — генеруємо короткий; унікальність перевіряє сховище.
    public Product Add(string sku, string name, string unit, decimal price,
        int quantity = 0, string? category = null, string? id = null)
    {
        var product = Product.Create(id ?? Guid.NewGuid().ToString("N")[..8], sku, name, unit, price, category, quantity);
        _store.Add(product);   // інваріанти вже перевірив Product.Create
        return product;
    }

    // Прихід на склад.
    public Product Receive(string id, int quantity)
    {
        Product product = Get(id);
        product.RegisterArrival(quantity);
        _store.Update(product);
        return product;
    }

    // Видача зі складу.
    public Product Issue(string id, int quantity)
    {
        Product product = Get(id);
        product.Issue(quantity);
        _store.Update(product);
        return product;
    }

    public Product ChangePrice(string id, decimal newPrice)
    {
        Product product = Get(id);
        product.ChangePrice(newPrice);
        _store.Update(product);
        return product;
    }

    public IReadOnlyList<Product> All() => _store.List();

    public Product? Find(string id) => _store.GetById(id);

    // Додаткове завдання 2: пошук з довільною умовою (підготовка до LINQ тижнів 6–7).
    public IReadOnlyList<Product> Find(Func<Product, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }

    // Відсутність запису на сценарії зміни — це помилка, а не тихий null.
    private Product Get(string id) =>
        _store.GetById(id) ?? throw new InvalidOperationException($"Немає запису з id={id}.");
}
