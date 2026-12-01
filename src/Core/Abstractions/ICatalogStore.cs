using Core.Domain;

namespace Core.Abstractions;

// Контракт сховища товарів: лише те, що потрібно CatalogService.
// Нічого про файли, JSON чи БД — це деталі реалізацій у Core/Storage.
public interface ICatalogStore
{
    // IReadOnlyList: зовнішній код не може змінити набір записів в обхід Add/Update/Remove.
    IReadOnlyList<Product> List();

    // Product? — запису з таким id може не бути, це нормальний результат пошуку.
    Product? GetById(string id);

    void Add(Product item);

    void Update(Product item);

    bool Remove(string id);
}
