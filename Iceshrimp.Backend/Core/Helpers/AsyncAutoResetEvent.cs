namespace Iceshrimp.Backend.Core.Helpers;

public sealed class AsyncAutoResetEvent(bool signaled = false)
{
	public bool Signaled { get; private set; } = signaled;

	private readonly List<TaskCompletionSource<bool>>    _noResetTaskCompletionSources = [];
	private readonly List<TaskCompletionSource<bool>>    _taskCompletionSources        = [];
	private readonly List<CancellationTokenRegistration> _noResetCallbackRegistrations = [];
	private readonly List<CancellationTokenRegistration> _callbackRegistrations        = [];
	private readonly Lock                                _lock                         = new();

	public Task<bool> WaitAsync(CancellationToken cancellationToken = default)
	{
		lock (_lock)
		{
			if (Signaled)
			{
				Signaled = false;
				return Task.FromResult(true);
			}

			var tcs = new TaskCompletionSource<bool>();
			var reg = cancellationToken.Register(Callback, (this, tcs));
			_callbackRegistrations.Add(reg);
			_taskCompletionSources.Add(tcs);
			return tcs.Task;
		}
	}

	public Task<bool> WaitWithoutResetAsync(CancellationToken cancellationToken = default)
	{
		lock (_lock)
		{
			if (Signaled)
				return Task.FromResult(true);

			var tcs = new TaskCompletionSource<bool>();
			var reg = cancellationToken.Register(Callback, (this, tcs));
			_noResetCallbackRegistrations.Add(reg);
			_noResetTaskCompletionSources.Add(tcs);
			return tcs.Task;
		}
	}

	public void Set()
	{
		lock (_lock)
		{
			Signaled = true;
			foreach (var tcs in _noResetTaskCompletionSources)
				tcs.TrySetResult(true);
			_noResetTaskCompletionSources.Clear();

			foreach (var reg in _noResetCallbackRegistrations)
				reg.Dispose();
			_noResetCallbackRegistrations.Clear();

			if (_taskCompletionSources.Count == 0) return;

			Signaled = false;
			foreach (var tcs in _taskCompletionSources)
				tcs.TrySetResult(true);
			_taskCompletionSources.Clear();

			foreach (var reg in _callbackRegistrations)
				reg.Dispose();
			_callbackRegistrations.Clear();
		}
	}

	private static void Callback(object? state)
	{
		var (ev, tcs) = ((AsyncAutoResetEvent, TaskCompletionSource<bool>))state!;
		lock (ev._lock)
		{
			if (tcs.Task.IsCompleted) return;
			tcs.TrySetCanceled();
			ev._taskCompletionSources.Remove(tcs);
			ev._noResetTaskCompletionSources.Remove(tcs);
		}
	}
}