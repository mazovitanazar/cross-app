using Core;
using Core.Abstractions;
using Core.Storage;

// Додаткове завдання 3: фабрика сховища. Вибір реалізації за аргументами винесено з Program.cs
// в окремий тип, але він лишається в Cli — частиною composition root. Core про конкретні класи не знає.
public static class StoreFactory
{
    public static string DefaultDataPath => Path.Combine(AppContext.BaseDirectory, "data", "catalog.json");

    public static ICatalogStore Create(string[] args)
    {
        ICatalogStore store = args.Contains("--file")
            ? new FileCatalogStore(DefaultDataPath)
            : new InMemoryCatalogStore(SampleData.Products());
        return args.Contains("--cache") ? new CachingCatalogStore(store) : store;
    }
}
