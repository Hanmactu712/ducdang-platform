using Microsoft.Extensions.Options;

namespace DucDang.Platform.Hosting.Configuration;

/// <summary>
/// Minimal <see cref="IOptionsMonitor{TOptions}"/> wrapper for unit tests constructing options inline.
/// </summary>
public static class StaticOptionsMonitor
{
    /// <summary>Create.</summary>
    /// <param name="value">value.</param>
    /// <returns>Operation result.</returns>
    public static IOptionsMonitor<T> Create<T>(T value) where T : class =>
        new Instance<T>(value);

    private sealed class Instance<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }
}
