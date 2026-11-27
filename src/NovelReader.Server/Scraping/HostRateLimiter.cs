using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using NovelReader.Server.Configuration;

namespace NovelReader.Server.Scraping;

public sealed class HostRateLimiter
{
    private readonly ScrapingOptions _options;
    private readonly ConcurrentDictionary<string, HostGate> _gates = new(StringComparer.OrdinalIgnoreCase);

    public HostRateLimiter(IOptions<ScrapingOptions> options)
    {
        _options = options.Value;
    }

    public async Task<IDisposable> AcquireAsync(string host, CancellationToken cancellationToken)
    {
        var gate = _gates.GetOrAdd(host, _ => new HostGate(Math.Max(1, _options.MaxConcurrencyPerHost)));
        await gate.Semaphore.WaitAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var delay = TimeSpan.FromMilliseconds(_options.PerHostDelayMs + Random.Shared.Next(0, Math.Max(0, _options.JitterMs) + 1));
            var remaining = gate.NextAllowedUtc - now;
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, cancellationToken);
            }

            gate.NextAllowedUtc = DateTime.UtcNow + delay;
            return new HostLease(gate.Semaphore);
        }
        catch
        {
            gate.Semaphore.Release();
            throw;
        }
    }

    private sealed class HostLease(SemaphoreSlim semaphore) : IDisposable
    {
        private SemaphoreSlim? _semaphore = semaphore;

        public void Dispose()
        {
            Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }

    private sealed class HostGate
    {
        public HostGate(int concurrency)
        {
            Semaphore = new SemaphoreSlim(concurrency, concurrency);
        }

        public SemaphoreSlim Semaphore { get; }
        public DateTime NextAllowedUtc { get; set; } = DateTime.MinValue;
    }
}
