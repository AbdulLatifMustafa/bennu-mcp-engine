using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace CodexEngine.Parser;

/// <summary>
/// Extensible registration database mapping file paths and extensions to ILanguageAdapter providers.
/// </summary>
public class LanguageRegistry
{
    private readonly ConcurrentDictionary<string, ILanguageAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILanguageAdapter _genericFallbackAdapter;

    public LanguageRegistry(ILanguageAdapter genericFallbackAdapter)
    {
        _genericFallbackAdapter = genericFallbackAdapter ?? throw new ArgumentNullException(nameof(genericFallbackAdapter));
    }

    public void RegisterAdapter(ILanguageAdapter adapter)
    {
        if (adapter == null) throw new ArgumentNullException(nameof(adapter));
        _adapters[adapter.LanguageId] = adapter;
    }

    public ILanguageAdapter ResolveAdapter(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return _genericFallbackAdapter;

        foreach (var adapter in _adapters.Values)
        {
            if (adapter.CanHandle(filePath))
                return adapter;
        }

        return _genericFallbackAdapter;
    }

    public IEnumerable<ILanguageAdapter> RegisteredAdapters => _adapters.Values;
}
