using System.Collections.Concurrent;

namespace Bit.Core.Partner;

/// <summary>
/// Lets only one thing at a time change a business and its people, so that a call from the portal, an owner's
/// approval and the background job cannot undo each other's work.
/// </summary>
/// <remarks>It works within one process, and JAM Vault runs a single API process.</remarks>
public class PartnerBusinessLock
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public async Task<IDisposable> AcquireAsync(string businessExternalId)
    {
        var semaphore = _locks.GetOrAdd(businessExternalId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync();
        return new Releaser(semaphore);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        private int _disposed;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                semaphore.Release();
            }
        }
    }
}
