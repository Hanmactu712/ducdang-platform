namespace DucDang.Platform.Accounting.Vietnam.Fx;

/// <summary>
/// Snapshotted VND exchange rate quote used at order settlement under Decree 123/2020.
/// </summary>
/// <param name="Currency">Source currency code (<c>VND</c>, <c>USD</c>, <c>USDT</c>).</param>
/// <param name="RateToVnd">Exact decimal conversion rate to VND.</param>
/// <param name="Source">Provider name or <c>fallback-lkg</c>.</param>
/// <param name="IsFallback">True when fallback last-known-good rate was used (emits staleness alert).</param>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed record FxRateQuote(string Currency, decimal RateToVnd, string Source, bool IsFallback);

/// <summary>
/// Pluggable FX rate provider converting foreign-currency settlements (<c>USD</c>/<c>USDT</c>) to VND without checkout downtime.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public interface IFxRateProvider
{
    /// <summary>Resolves the conversion rate from <paramref name="currency"/> to VND.</summary>
    /// <param name="currency">ISO or crypto currency code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Exchange rate quote.</returns>
    Task<FxRateQuote> GetRateToVndAsync(string currency, CancellationToken ct = default);
}

/// <summary>
/// Cached bank transfer-rate FX provider treating <c>1 USDT = 1 USD</c> by default and falling back cleanly
/// to the configured last-known-good rate when upstream rate fetches fail.
/// </summary>
/// <remarks>
/// Part of the unified <c>DucDang.Platform</c> library.
/// </remarks>
public sealed class CachedBankTransferFxRateProvider : IFxRateProvider
{
    private readonly decimal _fallbackUsdToVndRate;
    private readonly Func<string, CancellationToken, Task<decimal>>? _liveFetcher;
    private decimal? _lastKnownGoodUsdRate;

    /// <summary>Initializes the FX rate provider.</summary>
    /// <param name="fallbackUsdToVndRate">Configured fallback VND rate per USD/USDT.</param>
    /// <param name="liveFetcher">Optional async live bank transfer-rate fetcher.</param>
    public CachedBankTransferFxRateProvider(
        decimal fallbackUsdToVndRate,
        Func<string, CancellationToken, Task<decimal>>? liveFetcher = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(fallbackUsdToVndRate);
        _fallbackUsdToVndRate = fallbackUsdToVndRate;
        _liveFetcher = liveFetcher;
    }

    /// <inheritdoc />
    public async Task<FxRateQuote> GetRateToVndAsync(string currency, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        var normalized = currency.Trim().ToUpperInvariant();
        if (normalized == "VND")
        {
            return new FxRateQuote("VND", 1m, "native", IsFallback: false);
        }

        var lookupCurrency = normalized == "USDT" ? "USD" : normalized;
        if (_liveFetcher is not null)
        {
            try
            {
                var rate = await _liveFetcher(lookupCurrency, ct).ConfigureAwait(false);
                if (rate > 0m)
                {
                    if (lookupCurrency == "USD")
                    {
                        _lastKnownGoodUsdRate = rate;
                    }

                    return new FxRateQuote(normalized, rate, "bank-transfer", IsFallback: false);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Fall back to LKG rate below so checkout never suffers downtime.
            }
        }

        return new FxRateQuote(
            normalized,
            _lastKnownGoodUsdRate ?? _fallbackUsdToVndRate,
            "fallback-lkg",
            IsFallback: true);
    }
}
