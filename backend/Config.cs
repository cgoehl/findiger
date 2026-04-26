using System.Collections.Concurrent;

namespace backend;

record ConfigKey;

record ConfigKey<TValue>(TValue FallbackValue) : ConfigKey;

record SimulatorEnabled() : ConfigKey<bool>(false);

interface IConfig
{
    T Get<T>(ConfigKey<T> key);
}

class Config : IConfig
{
    private readonly ConcurrentDictionary<ConfigKey, object> _values = new();
    
    public T Get<T>(ConfigKey<T> key)
    {
        return (T) _values.GetOrAdd(key, key => ReadValue((ConfigKey<T>)key));
    }

    private static T ReadValue<T>(ConfigKey<T> key)
    {
        var stringKey = key.GetType().Name;
        var stringValue = FromEnv(stringKey);
        return string.IsNullOrWhiteSpace(stringValue)
            ? key.FallbackValue
            : (T)Convert.ChangeType(stringValue, typeof(T));
    }

    private static string? FromEnv(string key)
    {
        return Environment.GetEnvironmentVariable($"FINDIGER_{key}");
    }
}