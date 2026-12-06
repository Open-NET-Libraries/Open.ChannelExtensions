#nullable enable
using System.Buffers;

namespace Open.ChannelExtensions.Tests;

/// <summary>
/// Batching and joining readers stop asking a source once it says it has no more items, and wait for their buffer instead.
/// These tests check that nothing is lost, repeated or left waiting when they do.
/// </summary>
/// <remarks>
/// Most tests use <see cref="ScriptedSource{T}"/> to complete the source at an exact point.
/// Every wait has a watchdog, so a reader that waits forever fails the test instead of hanging the run.
/// </remarks>
public static class ParkedReaderTests
{
	private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
	private const int BatchSize = 4;

	public enum ReaderKind { Batch, BatchToQueues, BatchAsMemory, Join }

	private static readonly CompleteAt[] AllPoints =
		[CompleteAt.LastItemRead, CompleteAt.FirstFalseWait, CompleteAt.FirstEmptyRead, CompleteAt.SecondEmptyRead, CompleteAt.Manual];
	private static readonly int[] expectedArray01 = [0, 1];
	private static readonly int[] expectedArray3331 = [3, 3, 3, 1];
	private static readonly int[] expectedArray012 = [0, 1, 2];

	// T1: every reader type, item count, completion point and reader setting.
	public static TheoryData<ReaderKind, int, CompleteAt, bool, bool> CompletionPoints()
	{
		var data = new TheoryData<ReaderKind, int, CompleteAt, bool, bool>();
		foreach (ReaderKind kind in Enum.GetValues<ReaderKind>())
		{
			// For Join the count is the number of lists of 3.
			int[] counts = kind == ReaderKind.Join ? [0, 1, 3] : [0, 2 * BatchSize, 2 * BatchSize + 2];
			bool[] syncOptions = kind == ReaderKind.Join ? [false] : [false, true];
			foreach (int count in counts)
			{
				foreach (CompleteAt point in AllPoints)
				{
					if (count == 0 && point == CompleteAt.LastItemRead) continue;
					foreach (bool singleReader in new[] { true, false })
					{
						foreach (bool sync in syncOptions)
							data.Add(kind, count, point, singleReader, sync);
					}
				}
			}
		}

		return data;
	}

	/// <summary>
	/// T1. Every item arrives once, in order, in full batches (except possibly the last),
	/// the reader reports the end, and the source is asked only a few times.
	/// </summary>
	[Theory]
	[MemberData(nameof(CompletionPoints))]
	public static async Task CompletesAtEveryPoint(ReaderKind kind, int count, CompleteAt point, bool singleReader, bool syncContinuations)
	{
		if (kind == ReaderKind.Join)
		{
			List<int>[] lists = Enumerable.Range(0, count).Select(i => Enumerable.Range(i * 3, 3).ToList()).ToArray();
			var source = new ScriptedSource<List<int>>(lists, point);
			ChannelReader<int> joined = source.Join(singleReader);
			Task<List<int[]>> drain = Task.Run(() => DrainAsync(joined, i => [i]));
			await FinishWhenManual(source, point);

			List<int[]> items = await drain.WaitAsync(Watchdog);
			Assert.Equal(Enumerable.Range(0, count * 3), items.SelectMany(i => i));
			await joined.Completion.WaitAsync(Watchdog);
			Assert.True(source.WaitCalls <= count + 3, $"The source was asked {source.WaitCalls} times for {count} lists.");
		}
		else
		{
			var source = new ScriptedSource<int>(Enumerable.Range(0, count), point);
			(ChannelReader<int[]> reader, Task completion) = CreateBatchReader(kind, source, singleReader, syncContinuations);
			Task<List<int[]>> drain = Task.Run(() => DrainAsync(reader, b => b));
			await FinishWhenManual(source, point);

			List<int[]> batches = await drain.WaitAsync(Watchdog);
			AssertBatches(count, batches);
			await completion.WaitAsync(Watchdog);
			int expectedBatches = (count + BatchSize - 1) / BatchSize;
			Assert.True(source.WaitCalls <= expectedBatches + 3, $"The source was asked {source.WaitCalls} times for {expectedBatches} batches.");
		}
	}

	/// <summary>
	/// T2. A reader built on a one-at-a-time scheduler queues its completion callback to that scheduler.
	/// While it waits it must let the scheduler go, or the callback that ends the stream can never run.
	/// Real channels only.
	/// </summary>
	[Theory]
	[InlineData(0)]
	[InlineData(2)]
	public static async Task ReleasesAnExclusiveScheduler(int items)
	{
		var pair = new ConcurrentExclusiveSchedulerPair();
		using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

		List<int>? firstBatch = null;
		bool more = await Task.Factory.StartNew(async () =>
		{
			var channel = Channel.CreateBounded<int>(10);
			BatchingChannelReader<int, List<int>> reader = channel.Reader.Batch(3);
			for (int i = 0; i < items; i++) Assert.True(channel.Writer.TryWrite(i));
			channel.Writer.Complete();

			if (items != 0)
			{
				Assert.True(await reader.WaitToReadAsync(cts.Token));
				Assert.True(reader.TryRead(out firstBatch));
			}

			return await reader.WaitToReadAsync(cts.Token);
		}, CancellationToken.None, TaskCreationOptions.None, pair.ExclusiveScheduler).Unwrap().WaitAsync(Watchdog);

		Assert.False(more);
		if (items != 0) Assert.Equal(expectedArray01, firstBatch);
	}

	/// <summary>
	/// T3. A caller can cancel a reader that is waiting for its source's completion,
	/// and the reader still works afterwards.
	/// </summary>
	[Theory]
	[InlineData(ReaderKind.Batch, true)]
	[InlineData(ReaderKind.Batch, false)]
	[InlineData(ReaderKind.Join, true)]
	[InlineData(ReaderKind.Join, false)]
	public static async Task CancelWhileWaitingThenContinue(ReaderKind kind, bool singleReader)
	{
		using var cts = new CancellationTokenSource();
		if (kind == ReaderKind.Join)
		{
			var source = new ScriptedSource<List<int>>([], CompleteAt.Manual);
			ChannelReader<int> reader = source.Join(singleReader);
			await CancelThenFinish(source, reader, cts);
		}
		else
		{
			var source = new ScriptedSource<int>([], CompleteAt.Manual);
			BatchingChannelReader<int, List<int>> reader = source.Batch(BatchSize, singleReader);
			await CancelThenFinish(source, reader, cts);
		}

		static async Task CancelThenFinish<TIn, TOut>(ScriptedSource<TIn> source, ChannelReader<TOut> reader, CancellationTokenSource cts)
		{
			Task<bool> wait = Task.Run(() => reader.WaitToReadAsync(cts.Token).AsTask());
			await source.WhenEndAnswered().WaitAsync(Watchdog);
			await cts.CancelAsync();

			await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait.WaitAsync(Watchdog));
			Assert.True(source.WaitCalls <= 2, $"The source was asked {source.WaitCalls} times.");

			source.Finish();
			Assert.False(await reader.WaitToReadAsync().AsTask().WaitAsync(Watchdog));
			await reader.Completion.WaitAsync(Watchdog);
		}
	}

	/// <summary>
	/// T4. When the source fails, every item read before the failure is delivered first,
	/// then the caller gets the source's exception.
	/// </summary>
	[Theory]
	[InlineData(CompleteAt.LastItemRead)]
	[InlineData(CompleteAt.FirstFalseWait)]
	[InlineData(CompleteAt.Manual)]
	public static async Task FaultedSourceDeliversThenThrows(CompleteAt point)
	{
		var fault = new InvalidOperationException("source failed");
		const int count = 2 * BatchSize + 2;

		// Batch
		{
			var source = new ScriptedSource<int>(Enumerable.Range(0, count), point, fault);
			BatchingChannelReader<int, List<int>> reader = source.Batch(BatchSize);
			var batches = new List<int[]>();
			Task drain = Task.Run(() => DrainAsync(reader, b => b.ToArray(), batches));
			await FinishWhenManual(source, point);

			Exception ex = await Assert.ThrowsAnyAsync<Exception>(() => drain.WaitAsync(Watchdog));
			Assert.True(Contains(ex, fault), $"The source's exception did not reach the caller: {ex}");
			AssertBatches(count, batches);
			await Assert.ThrowsAnyAsync<Exception>(() => reader.Completion.WaitAsync(Watchdog));
		}

		// Batch, then Join
		{
			var source = new ScriptedSource<int>(Enumerable.Range(0, count), point, fault);
			ChannelReader<int> reader = source.Batch(BatchSize).Join();
			var items = new List<int[]>();
			Task drain = Task.Run(() => DrainAsync(reader, i => [i], items));
			await FinishWhenManual(source, point);

			Exception ex = await Assert.ThrowsAnyAsync<Exception>(() => drain.WaitAsync(Watchdog));
			Assert.True(Contains(ex, fault), $"The source's exception did not reach the caller: {ex}");
			Assert.Equal(Enumerable.Range(0, count), items.SelectMany(i => i));
		}

		// Join alone: today it surfaces the exception either directly or wrapped, so only check that it gets through.
		{
			List<int>[] lists = [[0, 1, 2], [3, 4, 5]];
			var source = new ScriptedSource<List<int>>(lists, point, fault);
			ChannelReader<int> reader = source.Join();
			Task drain = Task.Run(() => DrainAsync(reader, i => [i]));
			await FinishWhenManual(source, point);

			Exception ex = await Assert.ThrowsAnyAsync<Exception>(() => drain.WaitAsync(Watchdog));
			Assert.True(Contains(ex, fault), $"The source's exception did not reach the caller: {ex}");
		}
	}

	/// <summary>
	/// T5. Several readers waiting on one reader all finish, and each item is seen once.
	/// </summary>
	[Theory]
	[InlineData(ReaderKind.Batch, false)]
	[InlineData(ReaderKind.Batch, true)]
	[InlineData(ReaderKind.Join, false)]
	public static async Task SeveralWaitingReadersAllFinish(ReaderKind kind, bool syncContinuations)
	{
		const int readers = 4;
		if (kind == ReaderKind.Join)
		{
			var source = new ScriptedSource<List<int>>([[0, 1, 2]], CompleteAt.Manual);
			ChannelReader<int> reader = source.Join();
			Task<List<int[]>>[] loops = Enumerable.Range(0, readers).Select(_ => Task.Run(() => DrainAsync(reader, i => [i]))).ToArray();
			await source.WhenEndAnswered(readers).WaitAsync(Watchdog);
			source.Finish();

			List<int[]>[] results = await Task.WhenAll(loops).WaitAsync(Watchdog);
			Assert.Equal(expectedArray012, results.SelectMany(r => r).SelectMany(i => i).Order());
			await reader.Completion.WaitAsync(Watchdog);
		}
		else
		{
			var source = new ScriptedSource<int>([0, 1, 2], CompleteAt.Manual);
			BatchingChannelReader<int, List<int>> reader = source.Batch(10, singleReader: false, allowSynchronousContinuations: syncContinuations);
			Task<List<int[]>>[] loops = Enumerable.Range(0, readers).Select(_ => Task.Run(() => DrainAsync(reader, b => b.ToArray()))).ToArray();
			await source.WhenEndAnswered(readers).WaitAsync(Watchdog);
			source.Finish();

			List<int[]>[] results = await Task.WhenAll(loops).WaitAsync(Watchdog);
			int[][] batches = results.SelectMany(r => r).ToArray();
			var item = Assert.Single(batches);
			Assert.Equal(expectedArray012, item);
			await reader.Completion.WaitAsync(Watchdog);
		}
	}

	/// <summary>
	/// T6a. A timeout still flushes a partial batch while the reader waits for the source's completion.
	/// </summary>
	[Fact]
	public static async Task TimeoutFlushesWhileWaiting()
	{
		var source = new ScriptedSource<int>([0, 1, 2], CompleteAt.Manual);
		BatchingChannelReader<int, List<int>> reader = source.Batch(10).WithTimeout(50);

		Assert.True(await reader.WaitToReadAsync().AsTask().WaitAsync(Watchdog));
		Assert.True(reader.TryRead(out List<int>? batch));
		Assert.Equal(expectedArray012, batch);
		Assert.False(source.Completion.IsCompleted);
		Assert.True(source.WaitCalls <= 4, $"The source was asked {source.WaitCalls} times.");

		source.Finish();
		Assert.False(await reader.WaitToReadAsync().AsTask().WaitAsync(Watchdog));
	}

	/// <summary>
	/// T6b. ForceBatch still releases a partial batch while the reader waits for the source's completion,
	/// and does nothing once the reader has finished.
	/// </summary>
	[Fact]
	public static async Task ForceBatchWhileWaiting()
	{
		var source = new ScriptedSource<int>([0, 1, 2], CompleteAt.Manual);
		BatchingChannelReader<int, List<int>> reader = source.Batch(10);

		Task<bool> wait = Task.Run(() => reader.WaitToReadAsync().AsTask());
		await source.WhenEndAnswered().WaitAsync(Watchdog);
		Assert.True(reader.ForceBatch());
		Assert.True(await wait.WaitAsync(Watchdog));
		Assert.True(reader.TryRead(out List<int>? batch));
		Assert.Equal(expectedArray012, batch);
		Assert.True(source.WaitCalls <= 3, $"The source was asked {source.WaitCalls} times.");

		source.Finish();
		Assert.False(await reader.WaitToReadAsync().AsTask().WaitAsync(Watchdog));
		await reader.Completion.WaitAsync(Watchdog);
		Assert.False(reader.ForceBatch());
	}

	/// <summary>
	/// T7. With synchronous continuations, code that runs right after the last wait can call back into the reader.
	/// </summary>
	[Fact]
	public static async Task SynchronousContinuationsCanCallBackIn()
	{
		var source = new ScriptedSource<int>([0, 1, 2], CompleteAt.Manual);
		BatchingChannelReader<int, List<int>> reader = source.Batch(10, allowSynchronousContinuations: true);

		Task<int> drain = Task.Run(async () =>
		{
			int seen = 0;
			while (await reader.WaitToReadAsync())
			{
				while (reader.TryRead(out List<int>? batch)) seen += batch.Count;
			}

			// Straight after the end, possibly still inside the reader's completion callback.
			Assert.False(reader.TryRead(out _));
			Assert.False(reader.ForceBatch());
			Assert.Same(reader, reader.WithTimeout(1));
			return seen;
		});

		await source.WhenEndAnswered().WaitAsync(Watchdog);
		source.Finish();
		Assert.Equal(3, await drain.WaitAsync(Watchdog));
	}

	/// <summary>
	/// T8. Batching a merged reader delivers every item and ends.
	/// </summary>
	[Fact]
	public static async Task BatchOverMerge()
	{
		var a = Channel.CreateBounded<int>(20);
		var b = Channel.CreateBounded<int>(20);
		for (int i = 0; i < 10; i++)
		{
			Assert.True(a.Writer.TryWrite(i));
			Assert.True(b.Writer.TryWrite(i + 10));
		}

		BatchingChannelReader<int, List<int>> reader = new[] { a.Reader, b.Reader }.Merge().Batch(BatchSize);
		a.Writer.Complete();
		b.Writer.Complete();

		List<int[]> batches = await DrainAsync(reader, x => x.ToArray()).WaitAsync(Watchdog);
		Assert.Equal(Enumerable.Range(0, 20), batches.SelectMany(x => x).Order());
		await reader.Completion.WaitAsync(Watchdog);
	}

	/// <summary>
	/// T9. A source that ends cancelled: the items before the cancellation are delivered.
	/// What happens next is recorded from master's behaviour, not designed; see the comments below.
	/// </summary>
	[Fact]
	public static async Task CancelledSource()
	{
		const int count = BatchSize + 2;

		// Batch
		{
			var channel = Channel.CreateBounded<int>(20);
			for (int i = 0; i < count; i++) Assert.True(channel.Writer.TryWrite(i));
			BatchingChannelReader<int, List<int>> reader = channel.Reader.Batch(BatchSize);
			channel.Writer.Complete(new OperationCanceledException());

			// Today (master and this branch): every item arrives and the reader ends normally.
			// The cancellation is not passed on, because a cancelled Completion has no Exception to complete the buffer with.
			List<int[]> batches = await DrainAsync(reader, b => b.ToArray()).WaitAsync(Watchdog);
			AssertBatches(count, batches);
			await reader.Completion.WaitAsync(Watchdog);
		}

		// Join
		{
			var channel = Channel.CreateBounded<List<int>>(20);
			Assert.True(channel.Writer.TryWrite([0, 1, 2]));
			ChannelReader<int> reader = channel.Reader.Join();
			channel.Writer.Complete(new OperationCanceledException());

			// Today: every item arrives. Then the reader either ends normally or throws the cancellation,
			// depending on whether the source's answer or the completion callback gets there first.
			var items = new List<int[]>();
			try
			{
				await DrainAsync(reader, i => [i], items).WaitAsync(Watchdog);
			}
			catch (Exception ex) when (Contains<OperationCanceledException>(ex) && ex is not TimeoutException)
			{
			}

			Assert.Equal(expectedArray012, items.SelectMany(i => i));
		}
	}

	/// <summary>
	/// T10. A chain of buffering readers (Batch, Join, Batch) delivers every item once, in order, and ends.
	/// </summary>
	[Theory]
	[InlineData(CompleteAt.LastItemRead)]
	[InlineData(CompleteAt.Manual)]
	public static async Task ChainOfReaders(CompleteAt point)
	{
		const int count = 10;
		var source = new ScriptedSource<int>(Enumerable.Range(0, count), point);
		BatchingChannelReader<int, List<int>> reader = source.Batch(4).Join().Batch(3);

		Task<List<int[]>> drain = Task.Run(() => DrainAsync(reader, b => b.ToArray()));
		await FinishWhenManual(source, point);

		List<int[]> batches = await drain.WaitAsync(Watchdog);
		Assert.Equal(Enumerable.Range(0, count), batches.SelectMany(b => b));
		Assert.Equal(expectedArray3331, batches.Select(b => b.Length));
		await reader.Completion.WaitAsync(Watchdog);
		Assert.True(source.WaitCalls <= 6, $"The source was asked {source.WaitCalls} times.");
	}

	private static (ChannelReader<int[]> Reader, Task Completion) CreateBatchReader(
		ReaderKind kind, ChannelReader<int> source, bool singleReader, bool syncContinuations)
	{
		switch (kind)
		{
			case ReaderKind.Batch:
			{
				BatchingChannelReader<int, List<int>> r = source.Batch(BatchSize, singleReader, syncContinuations);
				return (r.Transform(b => b.ToArray()), r.Completion);
			}
			case ReaderKind.BatchToQueues:
			{
				BatchingChannelReader<int, Queue<int>> r = source.BatchToQueues(BatchSize, singleReader, syncContinuations);
				return (r.Transform(b => b.ToArray()), r.Completion);
			}
			case ReaderKind.BatchAsMemory:
			{
				BatchingChannelReader<int, IMemoryOwner<int>> r = source.BatchAsMemory(BatchSize, singleReader, syncContinuations);
				return (r.Transform(b =>
				{
					int[] a = b.Memory.ToArray();
					b.Dispose();
					return a;
				}), r.Completion);
			}
			default:
				throw new ArgumentOutOfRangeException(nameof(kind));
		}
	}

	private static async Task FinishWhenManual<T>(ScriptedSource<T> source, CompleteAt point)
	{
		if (point != CompleteAt.Manual) return;
		await source.WhenEndAnswered().WaitAsync(Watchdog);
		source.Finish();
	}

	private static async Task<List<int[]>> DrainAsync<TItem>(ChannelReader<TItem> reader, Func<TItem, int[]> toArray, List<int[]>? into = null)
	{
		into ??= [];
		while (await reader.WaitToReadAsync())
		{
			while (reader.TryRead(out TItem? item))
				into.Add(toArray(item));
		}

		return into;
	}

	private static void AssertBatches(int count, List<int[]> batches)
	{
		Assert.Equal(Enumerable.Range(0, count), batches.SelectMany(b => b));
		for (int i = 0; i < batches.Count - 1; i++)
			Assert.Equal(BatchSize, batches[i].Length);
		if (batches.Count != 0)
			Assert.InRange(batches[^1].Length, 1, BatchSize);
	}

	private static bool Contains(Exception ex, Exception target)
		=> ex == target
		|| ex is AggregateException agg && agg.InnerExceptions.Any(e => Contains(e, target))
		|| ex.InnerException is not null && Contains(ex.InnerException, target);

	private static bool Contains<TException>(Exception ex) where TException : Exception
		=> ex is TException
		|| ex is AggregateException agg && agg.InnerExceptions.Any(Contains<TException>)
		|| ex.InnerException is not null && Contains<TException>(ex.InnerException);
}
