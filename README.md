# Open.ChannelExtensions

[![Open.ChannelExtensions: You write each step. The extensions run the pipeline.](https://raw.githubusercontent.com/Open-NET-Libraries/Open.ChannelExtensions/master/docsite/images/hero.svg)](https://open-net-libraries.github.io/Open.ChannelExtensions/)

[![NuGet](https://img.shields.io/nuget/v/Open.ChannelExtensions.svg?style=flat)](https://www.nuget.org/packages/Open.ChannelExtensions/)
[![Docs](https://github.com/Open-NET-Libraries/Open.ChannelExtensions/actions/workflows/docs.yml/badge.svg)](https://github.com/Open-NET-Libraries/Open.ChannelExtensions/actions/workflows/docs.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/Open-NET-Libraries/Open.ChannelExtensions/blob/master/LICENSE)

Extension methods for `System.Threading.Channels`: read, write, pipe, filter, batch and join channels with one call each, with a concurrency limit and bounded buffers where you want them, and completion and errors passed down the pipeline for you.

**[Documentation](https://open-net-libraries.github.io/Open.ChannelExtensions/)** · [Getting started](https://open-net-libraries.github.io/Open.ChannelExtensions/articles/getting-started.html) · [Before and after](https://open-net-libraries.github.io/Open.ChannelExtensions/articles/before-and-after.html) · [API reference](https://open-net-libraries.github.io/Open.ChannelExtensions/api/index.html) · [Release notes](https://open-net-libraries.github.io/Open.ChannelExtensions/articles/release-notes.html)

[![The features of Open.ChannelExtensions v11, one slide at a time.](https://raw.githubusercontent.com/Open-NET-Libraries/Open.ChannelExtensions/master/docsite/images/feature-slideshow.svg)](https://open-net-libraries.github.io/Open.ChannelExtensions/)

## Example

Charge 1,000 orders, four at a time, and save the receipts 100 at a time:

```cs
long batches = await Orders(1000)
    .ToChannel(capacity: 100)
    .PipeAsync(maxConcurrency: 4, ChargeAsync, capacity: 100)
    .Batch(100)
    .ReadAllAsync(SaveAsync);
```

`ChargeAsync` and `SaveAsync` are your own methods. The orders and the receipts each get a channel that holds at most 100, the last batch is released when the orders run out, and the `await` ends when it is saved. Written with `System.Threading.Channels` alone, the same pipeline takes 33 lines: see [Before and after](https://open-net-libraries.github.io/Open.ChannelExtensions/articles/before-and-after.html).

Or skip the test orders, charge the rest and save each receipt:

```cs
long saved = await Orders(1000)
    .ToChannel()
    .Filter(order => !order.IsTest)
    .Transform(Charge)
    .ReadAll(Save);
```

## What's in it

| | |
|---|---|
| **Read** | `ReadAll`, `ReadAllAsync`, `ReadAllConcurrentlyAsync`, `ReadUntilCancelled`, `AsAsyncEnumerable`, `ToListAsync` |
| **Write** | `ToChannel`, `Source`, `SourceAsync`, `WriteAll`, `WriteAllAsync`, `WriteAllConcurrentlyAsync` |
| **Pipe** | `Pipe`, `PipeAsync`, `TaskPipeAsync`, `PipeFilter`, `PipeTo` |
| **Shape** | `Filter`, `Transform`, `OfType`, `Batch` (with `WithTimeout` and `ForceBatch`), `BatchAsMemory`, `Join`, `Merge` |

Every example in the [documentation](https://open-net-libraries.github.io/Open.ChannelExtensions/) is compiled, run and checked before the site is published.

## Install

```shell
dotnet add package Open.ChannelExtensions
```

Targets .NET Standard 2.0 and 2.1, .NET 6, 8, 9, 10 and 11.
