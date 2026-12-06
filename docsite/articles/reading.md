# Reading

`ReadAll`, `ReadAllAsync`, `ReadAllConcurrentlyAsync` and `ReadUntilCancelled` read until the channel is complete, then return how many items they read.

## One at a time

[!code-csharp[](../samples/Reading.cs#read_all)]

`ReadAll` takes a synchronous step; `ReadAllAsync` takes one that returns a `ValueTask`:

[!code-csharp[](../samples/Reading.cs#read_all_async)]

Each step is awaited before the next item is read, so the items are handled in channel order. Both have overloads that also pass the item's index:

[!code-csharp[](../samples/Reading.cs#read_all_index)]

## Several at once

[!code-csharp[](../samples/Reading.cs#read_concurrently)]

`ReadAllConcurrentlyAsync` runs up to `maxConcurrency` steps at a time, so items finish out of order. `ReadAllConcurrently` is the same for a synchronous step.

## As an async stream, or a list

[!code-csharp[](../samples/Reading.cs#async_enumerable)]

`reader.ReadAllAsync()` with no step does the same: `ChannelReader<T>` has it built in, and on .NET Standard 2.0 this package adds it.

[!code-csharp[](../samples/Reading.cs#to_list)]

## Until a token is cancelled

`ReadUntilCancelled` (and `ReadUntilCancelledAsync`) reads until the channel completes or the token is cancelled, and returns the count either way:

[!code-csharp[](../samples/Reading.cs#read_until_cancelled)]

## Cancellation and errors

- `ReadAll` and `ReadAllAsync` throw `OperationCanceledException` when their token is cancelled. `ReadAllConcurrentlyAsync` with a `maxConcurrency` above 1 does not: like `ReadUntilCancelled`, it stops and returns the count. (`ToListAsync` takes no token.)
- If your step throws, the read stops and the exception is rethrown to the caller. Items still in the channel stay there. `ReadAllConcurrentlyAsync` with a `maxConcurrency` above 1 lets the steps already running finish, then throws an `AggregateException` that wraps the step's exception.
- If the channel was completed with an exception, the read throws it once the remaining items are read. See [Completion, errors and cancellation](completion-and-errors.md).

`deferredExecution: true` makes a read yield once before its first item, so the call returns to the caller before any step runs.
