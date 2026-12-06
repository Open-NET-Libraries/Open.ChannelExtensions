# Getting started

Open.ChannelExtensions adds extension methods to `System.Threading.Channels`. You write each step of the work as an ordinary method; the extensions read from the channels, run the steps, pass the results on and complete each channel when its source is done.

## Install

```shell
dotnet add package Open.ChannelExtensions
```

The package targets .NET Standard 2.0 and 2.1 (so .NET Framework 4.6.2 and later too), .NET 6, 8, 9, 10 and 11. The extensions are in the `Open.ChannelExtensions` namespace.

## A first pipeline

Charge 1,000 orders, four at a time, and save the receipts 100 at a time:

[!code-csharp[](../samples/GettingStarted.cs#first_pipeline)]

<div class="diagram">
<img class="themed-light" src="../images/themed/pipeline-light.svg" alt="The orders are written to a channel. Four charges run at once and write their receipts to a second channel. The batching reader gathers the receipts into lists of 100, and each list is saved." />
<img class="themed-dark" src="../images/themed/pipeline-dark.svg" alt="The orders are written to a channel. Four charges run at once and write their receipts to a second channel. The batching reader gathers the receipts into lists of 100, and each list is saved." />
</div>

Line by line:

1. `ToChannel` writes the orders into a new channel that holds at most 100, and completes the channel after the last one.
2. `PipeAsync` reads that channel, runs `ChargeAsync` on up to four orders at once, and writes each receipt to a second channel of 100. When the first channel is complete and every charge has finished, it completes the second.
3. `Batch(100)` gathers the receipts into a `List<Receipt>` of 100. The last list can be shorter: it is released when the receipts channel completes.
4. `ReadAllAsync` saves each list in turn and returns how many it read (here 10). The `await` ends when the last list is saved.

Each capacity is a limit on how far a stage may run ahead of the next: when a channel is full, the stage writing to it waits. Running four at a time, `PipeAsync` writes receipts in the order the charges finish, not the order of the orders.

`ChargeAsync`, `SaveAsync`, `Charge` and `Save` stand for your own code; `Orders(n)` returns `n` sample orders. Every sample on this site is compiled and run by the docs build.

## Filter and transform

Skip the test orders, charge the rest and save each receipt:

[!code-csharp[](../samples/GettingStarted.cs#filter_transform)]

`Filter` and `Transform` create no channel and start no task: they act on each item as the next stage reads it. See [Pipelines](pipelines.md) for when to use them and when to use `Pipe`.

## Next

| I want to... | Read |
|---|---|
| Consume a channel, one at a time or several at once | [Reading](reading.md) |
| Fill a channel from a collection or from tasks | [Writing](writing.md) |
| Chain steps, each with its own channel and concurrency | [Pipelines](pipelines.md) |
| Group items into batches, or flatten batches | [Batching and joining](batching-and-joining.md) |
| Know what happens when a step fails or is cancelled | [Completion, errors and cancellation](completion-and-errors.md) |
| Look up an overload | [API reference](../api/index.md) |
