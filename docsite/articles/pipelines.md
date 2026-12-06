# Pipelines

A pipeline is a chain of stages. There are two kinds, and they behave differently.

| | `Pipe`, `PipeAsync`, `TaskPipeAsync`, `PipeFilter` | `Filter`, `Transform`, `OfType` |
|---|---|---|
| Creates a channel | Yes, with the capacity you give | No |
| Runs | In the background, as soon as it is created | Only when the next stage reads |
| Concurrency | Up to `maxConcurrency` items at once | One item per read |
| Use for | Slow or asynchronous steps (I/O, heavy work) | Cheap, synchronous steps |

## Pipe

[!code-csharp[](../samples/Pipelines.cs#pipe)]

`Pipe` reads every item, applies a synchronous step and writes the result to a new channel. It completes that channel when the source completes. With no capacity, the new channel is unbounded.

## PipeAsync

[!code-csharp[](../samples/Pipelines.cs#pipe_async)]

`PipeAsync` takes a step that returns a `ValueTask<T>`, and `TaskPipeAsync` one that returns a `Task<T>`:

[!code-csharp[](../samples/Pipelines.cs#task_pipe_async)]

With a `maxConcurrency` above 1, results are written in the order they finish. Every `Pipe` overload also accepts a `Channel` in place of a `ChannelReader`, and `singleReader: true` when only one reader will read the output.

## PipeFilter

Splits a channel in two: items that match go to the returned reader, the rest to the `out` reader.

[!code-csharp[](../samples/Pipelines.cs#pipe_filter)]

`PipeFilterAsync` takes an asynchronous predicate.

## Filter, Transform and OfType

[!code-csharp[](../samples/Pipelines.cs#filter_transform_readers)]

[!code-csharp[](../samples/Pipelines.cs#of_type)]

These wrap the reader: nothing runs until an item is read, and the item is filtered or transformed on the reading thread. Two things follow:

- If the predicate or transform throws, the reader that took the item gets the exception, and that item is gone.
- With several readers at once, the function runs on each of them at the same time, so it must be safe to call concurrently.

`Transform` on a `Channel` returns a `TransformChannel`: a channel whose writer is the original and whose reader transforms.

## Joining two pipelines

`PipeTo` reads a channel into another channel's writer. Given a `Channel`, or `complete: true`, it then completes the target the way the read ended: normally, or with the read's exception. `PropagateCompletion` only passes the completion on; see [Completion, errors and cancellation](completion-and-errors.md).
