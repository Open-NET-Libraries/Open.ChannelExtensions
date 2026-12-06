#nullable enable
namespace Open.ChannelExtensions.Tests;

/// <summary>
/// When a <see cref="ScriptedSource{T}"/> completes its <see cref="ChannelReader{T}.Completion"/>.
/// </summary>
public enum CompleteAt
{
	/// <summary>Inside the <c>TryRead</c> that removes the last item (what a bounded channel does).</summary>
	LastItemRead,

	/// <summary>Inside the first <c>WaitToReadAsync</c> that answers "no more items".</summary>
	FirstFalseWait,

	/// <summary>Inside the first <c>TryRead</c> that finds the source empty.</summary>
	FirstEmptyRead,

	/// <summary>Inside the second <c>TryRead</c> that finds the source empty.</summary>
	SecondEmptyRead,

	/// <summary>Only when the test calls <see cref="ScriptedSource{T}.Finish"/>.</summary>
	Manual,
}

/// <summary>
/// A channel reader with a fixed list of items, whose <see cref="Completion"/> completes at a point the test chooses.
/// Once its items are gone, <see cref="WaitToReadAsync"/> answers "no more items" (or fails, if given an exception),
/// even while <see cref="Completion"/> is still pending. That is the gap between a channel's last read
/// and the moment a reader's completion callback runs, held open on purpose.
/// </summary>
public sealed class ScriptedSource<T> : ChannelReader<T>
{
	private readonly Lock _sync = new();
	private readonly Queue<T> _items;
	private readonly CompleteAt _completeAt;
	private readonly Exception? _fault;
	private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private readonly List<(int Count, TaskCompletionSource Signal)> _endWaiters = [];
	private int _waitCalls;
	private int _endAnswers;
	private int _emptyReads;

	///<summary>Constructs a ScriptedSource</summary>
	/// <param name="items">The items, in order.</param>
	/// <param name="completeAt">When <see cref="Completion"/> completes.</param>
	/// <param name="fault">If set, the source ends with this exception instead of finishing cleanly.</param>
	public ScriptedSource(IEnumerable<T> items, CompleteAt completeAt, Exception? fault = null)
	{
		_items = new Queue<T>(items);
		_completeAt = completeAt;
		_fault = fault;
		if (completeAt == CompleteAt.LastItemRead && _items.Count == 0)
			throw new ArgumentException("LastItemRead needs at least one item.", nameof(completeAt));
	}

	/// <summary>How many times <see cref="WaitToReadAsync"/> has been called.</summary>
	public int WaitCalls => Volatile.Read(ref _waitCalls);

	/// <inheritdoc />
	public override Task Completion => _completion.Task;

	/// <summary>Completes <see cref="Completion"/> (with the fault, if one was given).</summary>
	public void Finish()
	{
		if (_fault is null) _completion.TrySetResult();
		else _completion.TrySetException(_fault);
	}

	/// <summary>
	/// Completes when <see cref="WaitToReadAsync"/> has answered "no more items" (or failed) at least <paramref name="count"/> times.
	/// </summary>
	public Task WhenEndAnswered(int count = 1)
	{
		lock (_sync)
		{
			if (_endAnswers >= count) return Task.CompletedTask;
			var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			_endWaiters.Add((count, signal));
			return signal.Task;
		}
	}

	/// <inheritdoc />
	public override bool TryRead(out T item)
	{
		lock (_sync)
		{
			if (_items.Count != 0)
			{
				item = _items.Dequeue();
				if (_items.Count == 0 && _completeAt == CompleteAt.LastItemRead) Finish();
				return true;
			}

			_emptyReads++;
			if (_completeAt == CompleteAt.FirstEmptyRead && _emptyReads == 1
			|| _completeAt == CompleteAt.SecondEmptyRead && _emptyReads == 2)
			{
				Finish();
			}
		}

		item = default!;
		return false;
	}

	/// <inheritdoc />
	public override ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default)
	{
		Interlocked.Increment(ref _waitCalls);
		List<TaskCompletionSource>? toSignal = null;
		lock (_sync)
		{
			if (_items.Count != 0)
				return new ValueTask<bool>(true);

			_endAnswers++;
			if (_completeAt == CompleteAt.FirstFalseWait && _endAnswers == 1) Finish();

			for (int i = _endWaiters.Count - 1; i >= 0; i--)
			{
				if (_endAnswers < _endWaiters[i].Count) continue;
				(toSignal ??= []).Add(_endWaiters[i].Signal);
				_endWaiters.RemoveAt(i);
			}
		}

		if (toSignal is not null)
		{
			foreach (TaskCompletionSource signal in toSignal)
				signal.TrySetResult();
		}

		return _fault is null
			? new ValueTask<bool>(false)
			: new ValueTask<bool>(Task.FromException<bool>(_fault));
	}
}
