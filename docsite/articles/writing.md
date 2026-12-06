# Writing

## From a collection to a new channel

[!code-csharp[](../samples/Writing.cs#to_channel)]

`ToChannel` creates the channel (bounded if you give a capacity), starts writing at once and completes the channel after the last item. It accepts an `IEnumerable<T>`, an `IAsyncEnumerable<T>` or a `TextReader` (one item per line). `ToChannelAsync` does the same for a sequence of `Task<T>`, `ValueTask<T>` or `Func<T>`, with an optional `maxConcurrency`.

Writing starts on the calling thread and runs until the channel is full; it continues in the background as the reader makes room. With an unbounded channel that means the whole collection is written before `ToChannel` returns, unless you pass `deferredExecution: true`.

## Into a channel you already have

`Source` and `SourceAsync` fill a channel you created and return its reader, ready to chain:

[!code-csharp[](../samples/Writing.cs#source)]

[!code-csharp[](../samples/Writing.cs#source_async)]

## On the writer

`WriteAll` writes a collection and returns a task with the count. With `complete: true` it completes the channel afterwards:

[!code-csharp[](../samples/Writing.cs#write_all)]

`WriteAllAsync` awaits each `Task<T>`, `ValueTask<T>` or `Func<T>` in turn and writes the results in order. `WriteAllConcurrentlyAsync` runs up to `maxConcurrency` of them at once and writes each result as it arrives:

[!code-csharp[](../samples/Writing.cs#write_concurrently)]

`WriteAllLines` writes each line of a `TextReader`.

## When the source fails

If enumerating the source (or awaiting one of its tasks) throws, the write stops and the exception is rethrown to whoever awaits the write. With `complete: true`, or through `ToChannel` and `Source`, the channel is also completed with that exception, so the reader sees it after the items already written. `WriteAllConcurrentlyAsync` (with a `maxConcurrency` above 1) wraps it in an `AggregateException`, both for the caller and for the channel.

If the channel is already complete when writing starts, the write throws `ChannelClosedException`.
