namespace Open.ChannelExtensions.Tests;

/// <summary>
/// Once a source has said it has no more items, a batching or joining reader
/// must wait for its buffer instead of asking the source again in a loop.
/// </summary>
/// <remarks>
/// When a source channel finishes, its <c>WaitToReadAsync</c> returns <see langword="false"/> at once.
/// The reader's buffer is only completed later, by a continuation on the source's
/// <see cref="ChannelReader{T}.Completion"/> that runs on the thread pool.
/// <see cref="FinishedSource{T}"/> holds that gap open so the test can count how often the reader polls during it.
/// </remarks>
public static class WaitLoopTests
{
	[Fact]
	public static Task BatchReaderDoesNotPollAFinishedSource()
		=> AssertWaitsWithoutPolling<int, List<int>>(source => source.Batch(10));

	[Fact]
	public static Task BatchReaderWithTimeoutDoesNotPollAFinishedSource()
		=> AssertWaitsWithoutPolling<int, List<int>>(source => source.Batch(10).WithTimeout(TimeSpan.FromMilliseconds(50)));

	[Fact]
	public static Task JoinReaderDoesNotPollAFinishedSource()
		=> AssertWaitsWithoutPolling<int[], int>(source => source.Join());

	private static async Task AssertWaitsWithoutPolling<TIn, TOut>(Func<ChannelReader<TIn>, ChannelReader<TOut>> wrap)
	{
		var source = new FinishedSource<TIn>();
		ChannelReader<TOut> reader = wrap(source);

		// Run on the thread pool: a reader that loops would otherwise block this test's thread.
		Task<bool> wait = Task.Run(() => reader.WaitToReadAsync().AsTask());
		await Task.Delay(200);
		int pollsBeforeCompletion = source.WaitCalls;

		source.Finish();
		Assert.False(await wait.WaitAsync(TimeSpan.FromSeconds(10)));

		// One call, maybe two, is expected. A reader that loops makes thousands in 200 ms.
		Assert.True(pollsBeforeCompletion is >= 1 and <= 2,
			$"The reader asked the finished source {pollsBeforeCompletion} times before its completion ran.");
	}

	/// <summary>
	/// A source that has no more items, but whose <see cref="Completion"/> has not finished yet.
	/// </summary>
	private sealed class FinishedSource<T> : ChannelReader<T>
	{
		private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
		private int _waitCalls;

		public int WaitCalls => Volatile.Read(ref _waitCalls);

		public override Task Completion => _completion.Task;

		public void Finish() => _completion.TrySetResult();

		public override bool TryRead(out T item)
		{
			item = default!;
			return false;
		}

		public override ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default)
		{
			Interlocked.Increment(ref _waitCalls);
			return new ValueTask<bool>(false);
		}
	}
}
