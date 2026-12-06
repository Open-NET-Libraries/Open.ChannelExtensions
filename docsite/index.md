---
title: Open.ChannelExtensions
---

<div class="banner">
<img class="themed-light" src="images/themed/hero-light.svg" alt="Open.ChannelExtensions: You write each step. The extensions run the pipeline." />
<img class="themed-dark" src="images/themed/hero-dark.svg" alt="Open.ChannelExtensions: You write each step. The extensions run the pipeline." />
</div>

Extension methods for `System.Threading.Channels`: read, write, pipe, filter, batch and join channels with one call each, with a concurrency limit and bounded buffers where you want them, and completion and errors passed down the pipeline for you.

<div class="banner">
<img class="themed-light" src="images/themed/feature-slideshow-light.svg" alt="The features of Open.ChannelExtensions v11, one slide at a time." />
<img class="themed-dark" src="images/themed/feature-slideshow-dark.svg" alt="The features of Open.ChannelExtensions v11, one slide at a time." />
</div>

[!code-csharp[](samples/GettingStarted.cs#first_pipeline)]

That is the whole pipeline: the orders are charged four at a time, the receipts saved 100 at a time, and the `await` ends when the last batch is saved. See [Getting started](articles/getting-started.md) for what each line does.

The same pipeline written with `System.Threading.Channels` alone takes 33 lines: see [Before and after](articles/before-and-after.md).

## Start here

| I want to... | Read |
|---|---|
| Install it and build a first pipeline | [Getting started](articles/getting-started.md) |
| See what it saves you, against plain channels | [Before and after](articles/before-and-after.md) |
| Consume a channel, one at a time or several at once | [Reading](articles/reading.md) |
| Fill a channel from a collection or from tasks | [Writing](articles/writing.md) |
| Chain steps, each with its own channel and concurrency | [Pipelines](articles/pipelines.md) |
| Group items into batches, or flatten batches | [Batching and joining](articles/batching-and-joining.md) |
| Know what happens when a step fails or is cancelled | [Completion, errors and cancellation](articles/completion-and-errors.md) |
| Look up a method | [API reference](api/index.md) |

Every code sample on this site is compiled, run and checked by the build before the site is published.
