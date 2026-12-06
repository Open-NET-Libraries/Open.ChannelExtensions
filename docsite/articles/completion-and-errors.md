# Completion, errors and cancellation

## Completion flows down the pipeline

A stage that creates a channel (`ToChannel`, `Source`, `Pipe`, `PipeAsync`, `PipeFilter`) completes it when its source is complete and its own work is done. Each reader in the chain then ends once it has read everything, so one `await` on the last read covers the whole pipeline.

A reader's `Completion` task finishes only when its channel is complete **and empty**. Awaiting `Completion` on a channel nobody reads waits forever.

## When a step fails

[!code-csharp[](../samples/Completion.cs#step_fails)]

When a step in `Pipe`, `PipeAsync`, `TaskPipeAsync` or `PipeFilter` throws:

1. The stage stops taking new items.
2. It completes its output channel with an `AggregateException` whose inner exception is the step's.
3. The next stage reads what was written before the failure, then gets that exception.

Each further `Pipe` stage the failure passes through wraps it in another `AggregateException`. `Flatten()` finds the original:

[!code-csharp[](../samples/Completion.cs#step_fails_flatten)]

`Filter`, `Transform` and `OfType` don't wrap: their function runs inside the read, so the reader gets the exception itself, and the item that caused it is gone.

## When a pipe is cancelled

> [!WARNING]
> Cancelling the token given to `Pipe`, `PipeAsync`, `TaskPipeAsync` or `PipeFilter` completes its output **normally**. The next stage cannot tell a cancelled pipe from one that finished: it reads what was written, then ends without an exception. The items not yet taken stay in the source channel.

[!code-csharp[](../samples/Completion.cs#pipe_cancelled)]

If you need to know, check the token after the read: `token.ThrowIfCancellationRequested()`.

A cancelled *read* is different. `ReadAll`, `ReadAllAsync` and the other read extensions throw `OperationCanceledException` when their own token is cancelled. `ReadUntilCancelled` is the exception: it returns the count instead.

## Passing completion on

[!code-csharp[](../samples/Completion.cs#propagate_completion)]

`PropagateCompletion` completes the target when the source's `Completion` finishes, that is, once the source is complete and has been read to the end. A failure is passed on wrapped in an `AggregateException`. A source that ends cancelled completes the target normally.

`CompleteAsync` completes a channel's writer and returns its reader's `Completion`.

## Writing to a closed channel

`ThrowIfClosed` throws `ChannelClosedException` if the writer has already been completed normally; a writer completed with an exception passes the check. `WaitToWriteAndThrowIfClosedAsync` waits for room to write and throws `ChannelClosedException` if the channel completes instead. The write extensions call it before they start.
