# Before and after

The pipeline from [Getting started](getting-started.md), written twice: with `System.Threading.Channels` alone, and with the extensions. Both charge 1,000 orders four at a time, save the receipts 100 at a time, and pass completion and failures on. The docs build runs both and checks that they save the same receipts in the same number of batches.

## With System.Threading.Channels alone: 33 lines

[!code-csharp[](../samples/BeforeAfter.cs#plain_pipeline)]

## With Open.ChannelExtensions: 5 lines

[!code-csharp[](../samples/GettingStarted.cs#first_pipeline)]

The counts are the lines of each sample, without blank lines or comments, as `docsite/tools/count-region-lines.ps1` counts them.

## What the extensions do for you

Each line of the short version stands for a part of the long one:

| Extensions | What it replaces |
|---|---|
| `ToChannel(capacity: 100)` | Creating the channel and a task that writes the orders, completes the channel after the last one, and completes it with the exception if enumerating the orders fails. |
| `PipeAsync(maxConcurrency: 4, ChargeAsync, capacity: 100)` | Creating the second channel, starting four tasks that read and charge, and completing the second channel when all four are done (with their exception if one failed). |
| `Batch(100)` | Collecting receipts into a list, starting a new list at 100, and saving the last, shorter list after the loop. |
| `ReadAllAsync(SaveAsync)` | The read loop and the count. |

## What the long version still lacks

- **No cancellation.** `ToChannel`, `PipeAsync` and `ReadAllAsync` each take a `CancellationToken`.
- **A failing charge doesn't stop the others.** The three other tasks keep charging until the orders run out. `PipeAsync` stops taking new orders as soon as one step fails.
- **No timeout for a partial batch.** `Batch(100).WithTimeout(...)` releases a batch that has waited too long; see [Batching and joining](batching-and-joining.md).
