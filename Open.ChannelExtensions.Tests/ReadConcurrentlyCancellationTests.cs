using System.Collections.Concurrent;

namespace Open.ChannelExtensions.Tests;

/// <summary>
/// Defines the cancellation contract of <c>ReadAllConcurrentlyAsync</c> (maxConcurrency &gt; 1)
/// and pins issue #65: a cancellation that races with still-queued workers must surface as
/// <see cref="OperationCanceledException"/>, never <see cref="ArgumentOutOfRangeException"/>.
/// </summary>
public static class ReadConcurrentlyCancellationTests
{
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

	/// <summary>
	/// Runs queued tasks only when told to, so a cancellation can be interleaved deterministically
	/// with workers that are scheduled but not yet running.
	/// </summary>
	private sealed class ManualScheduler : TaskScheduler
	{
		private readonly ConcurrentQueue<Task> _queue = new();
		public bool RunNext() => _queue.TryDequeue(out Task? task) && TryExecuteTask(task);
		protected override void QueueTask(Task task) => _queue.Enqueue(task);
		protected override bool TryExecuteTaskInline(Task task, bool previouslyQueued) => false;
		protected override IEnumerable<Task> GetScheduledTasks() => _queue.ToArray();
	}

	// Established contract (already honored by the early-return guard): a token that is already
	// cancelled on entry yields a canceled task.
	[Fact]
	public static async Task TokenAlreadyCancelled_SurfacesOperationCanceled()
	{
		var channel = Channel.CreateUnbounded<int>();
		using var cts = new CancellationTokenSource();
		cts.Cancel();

		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => channel.Reader.ReadAllConcurrentlyAsync(2, _ => default, cts.Token));
	}

	// Issue #65. Workers are started with the caller's token; if it cancels while they are still
	// queued they go canceled before the catch that signals the linked token runs, and the
	// WhenAll continuation hands that unsignaled linked token to Task.FromCanceled. Correct
	// outcome: a clean OperationCanceledException, never ArgumentOutOfRangeException. The
	// ManualScheduler makes the race deterministic (no timing window).
	[Fact]
	public static async Task CancelWhileWorkersQueued_SurfacesOperationCanceled_NotArgumentOutOfRange()
	{
		using var caller = new CancellationTokenSource();
		var scheduler = new ManualScheduler();
		var channel = Channel.CreateUnbounded<int>();

		var start = Task.Factory.StartNew(
			() => channel.Reader.ReadAllConcurrentlyAsync(2, _ => default, caller.Token),
			CancellationToken.None, TaskCreationOptions.None, scheduler);
		scheduler.RunNext();
		Task<long> read = await start;

		var callbackEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var resumeCallbacks = new ManualResetEventSlim();
		using var registration = caller.Token.Register(() =>
		{
			callbackEntered.SetResult();
			resumeCallbacks.Wait();
		});

		Task cancellation = caller.CancelAsync();
		try
		{
			await callbackEntered.Task.WaitAsync(Timeout);
			while (scheduler.RunNext()) { }

			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read.WaitAsync(Timeout));
		}
		finally
		{
			resumeCallbacks.Set();
			await cancellation;
		}
	}

	// Regression guard: the fix must not disturb the normal (uncancelled) path.
	[Fact]
	public static async Task NoCancellation_ReadsEveryItem()
	{
		var channel = Channel.CreateUnbounded<int>();
		const int n = 1000;
		for (int i = 0; i < n; i++) Assert.True(channel.Writer.TryWrite(i));
		channel.Writer.Complete();

		int sum = 0;
		long count = await channel.Reader
			.ReadAllConcurrentlyAsync(4, i => { Interlocked.Add(ref sum, i); return default; })
			.WaitAsync(Timeout);

		Assert.Equal(n, count);
		Assert.Equal(Enumerable.Range(0, n).Sum(), sum);
	}

	// Regression guard: a throwing receiver still faults with the original exception, not AOORE.
	[Fact]
	public static async Task ReceiverThrows_FaultsWithoutArgumentOutOfRange()
	{
		var channel = Channel.CreateUnbounded<int>();
		for (int i = 0; i < 1000; i++) Assert.True(channel.Writer.TryWrite(i));
		channel.Writer.Complete();

		AggregateException ex = await Assert.ThrowsAsync<AggregateException>(
			() => channel.Reader.ReadAllConcurrentlyAsync(4, i =>
			{
				if (i == 500) throw new InvalidOperationException("boom");
				return default;
			}).WaitAsync(Timeout));

		Assert.Contains(ex.Flatten().InnerExceptions, e => e is InvalidOperationException);
	}
}
