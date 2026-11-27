namespace Vsd2Vsdx.Core.Conversion;

public sealed class ProviderRegistry
{
    private readonly List<IConversionProvider> _providers = [];

    public IReadOnlyList<IConversionProvider> Providers => _providers;

    public void Register(IConversionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        if (_providers.Any(p => string.Equals(p.Id, provider.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"A provider with id '{provider.Id}' is already registered.");
        _providers.Add(provider);
    }

    /// <summary>
    /// Returns the requested provider, or the highest-priority available one when
    /// <paramref name="id"/> is null. Throws with a user-readable reason if none fits.
    /// </summary>
    public IConversionProvider Resolve(string? id = null)
    {
        if (id is not null)
        {
            var p = _providers.FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))
                ?? throw new ProviderResolutionException(
                    $"Unknown provider '{id}'. Known providers: {string.Join(", ", _providers.Select(x => x.Id))}.");
            var a = p.CheckAvailability();
            if (!a.IsAvailable)
                throw new ProviderResolutionException($"Provider '{p.Id}' is not available: {a.Detail}");
            return p;
        }

        var reasons = new List<string>();
        foreach (var p in _providers.OrderByDescending(x => x.Priority))
        {
            var a = p.CheckAvailability();
            if (a.IsAvailable)
                return p;
            reasons.Add($"{p.Id}: {a.Detail}");
        }

        throw new ProviderResolutionException(
            reasons.Count == 0
                ? "No conversion providers are registered."
                : "No conversion provider is available." + Environment.NewLine + string.Join(Environment.NewLine, reasons));
    }
}

public sealed class ProviderResolutionException(string message) : Exception(message);
