# Writing

## From a collection to a new channel

[!code-csharp[](../samples/Writing.cs#to_channel)]

`ToChannel` creates the channel (bounded if you give a capacity), starts writing at once and completes the channel after the last item. It accepts an `IEnumerable<T>`, an `IAsyncEnumerable<T>` or a `TextReader` (one item per line). `ToChannelAsync` does the same for a sequence of `Task<T>`, `ValueTask<T>` or `Func<T>`, with an optional `maxConcurrency`.

Writing starts on the calling thread and runs until it has to wait: for room in a full channel, or for the next item of an asynchronous source. It continues in the background from there. So with an unbounded channel and an in-memory collection, the whole collection is written before `ToChannel` returns, unless you pass `deferredExecution: true`.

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

If enumerating the source (or awaiting one of its tasks) throws, the write stops and the exception is rethrown to whoever awaits the write. With `complete: true` the channel is also completed with that exception, so the reader sees it after the items already written. `WriteAllConcurrentlyAsync` (with a `maxConcurrency` above 1) wraps it in an `AggregateException`, both for the caller and for the channel.

`ToChannel`, `Source` and `SourceAsync` return the reader before writing ends, so they don't throw: they complete the channel with the exception, and the reader sees it there. (`Source` and `SourceAsync` also have overloads with an `out` task for the write itself.)

If the channel was already completed when writing starts, `WriteAll` and `WriteAllAsync` throw `ChannelClosedException`, or the channel's own exception if it was completed with one. `WriteAllConcurrentlyAsync` with a `maxConcurrency` above 1 throws the same, wrapped in an `AggregateException`.
