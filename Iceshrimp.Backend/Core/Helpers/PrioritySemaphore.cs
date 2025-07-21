using System.Threading.Channels;

namespace Iceshrimp.Backend.Core.Helpers;

internal readonly record struct PrioritizedItem(TaskCompletionSource Tcs, int Priority, long Index);

internal class Prioritizer : IComparer<PrioritizedItem>
{
    public int Compare(PrioritizedItem x, PrioritizedItem y)
    {
        var priorityComparison = x.Priority.CompareTo(y.Priority);
        return priorityComparison != 0 ? priorityComparison : x.Index.CompareTo(y.Index);
    }
}

public class PrioritySemaphore
{
    private readonly SemaphoreSlim              _semaphore;
    private          long                       _indexSeed;

    private readonly Channel<PrioritizedItem> _channel = Channel.CreateUnboundedPrioritized<PrioritizedItem>(new()
    {
        Comparer = new Prioritizer()
    });

    public PrioritySemaphore(int maxCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);

        _semaphore = new SemaphoreSlim(maxCount, maxCount);
    }

    public async ValueTask LimitAsync(int priority, CancellationToken ct = default)
    {
        // queue this task
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await _channel.Writer.WriteAsync(new PrioritizedItem(tcs, priority, ++_indexSeed), ct);

        // wait for a slot
        await _semaphore.WaitAsync(ct);
        try
        {
            // pick a task off the queue and run it
            var item = await _channel.Reader.ReadAsync(ct);
            item.Tcs.SetResult();
        }
        catch
        {
            // only release on exceptions. if successful, the caller will release the semaphore
            Release();
        }
        
        // wait for our turn
        await tcs.Task;
    }

    public void Release()
    {
        _semaphore.Release();
    }
}
