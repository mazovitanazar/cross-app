using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

// Додаткове завдання 1: декоратор. Приймає БУДЬ-ЯКИЙ ICatalogStore і сам є ICatalogStore —
// той самий контракт, нова поведінка: повторні читання не доходять до внутрішнього сховища.
// Записи йдуть у внутрішнє сховище і скидають кеш.
public sealed class CachingCatalogStore(ICatalogStore inner) : ICatalogStore
{
    private readonly ICatalogStore _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private IReadOnlyList<Product>? _list;
    private readonly Dictionary<string, Product?> _byId = new(StringComparer.OrdinalIgnoreCase);

    // Статистика для демонстрації: скільки читань обслужив кеш, а скільки — внутрішнє сховище.
    public int Hits { get; private set; }
    public int Misses { get; private set; }
    public string InnerName => _inner.GetType().Name;

    public IReadOnlyList<Product> List()
    {
        if (_list is not null)
        {
            Hits++;
            return _list;
        }
        Misses++;
        return _list = _inner.List();
    }

    public Product? GetById(string id)
    {
        if (_byId.TryGetValue(id, out Product? cached))
        {
            Hits++;
            return cached;
        }
        Misses++;
        return _byId[id] = _inner.GetById(id);
    }

    public void Add(Product item)
    {
        _inner.Add(item);
        Invalidate();
    }

    public void Update(Product item)
    {
        _inner.Update(item);
        Invalidate();
    }

    public bool Remove(string id)
    {
        bool removed = _inner.Remove(id);
        Invalidate();
        return removed;
    }

    private void Invalidate()
    {
        _list = null;
        _byId.Clear();
    }
}
