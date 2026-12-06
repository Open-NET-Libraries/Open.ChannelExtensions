// Runs every sample and checks what it produces, so the docs cannot drift from the library's behavior.
// Any failed check throws, which fails the docs workflow.
using Samples;

int checks = 0;

void Check(bool condition, string what)
{
    if (!condition) throw new InvalidOperationException($"Sample check failed: {what}");
    checks++;
    Console.WriteLine($"ok  {what}");
}

// A sample that hangs fails the run after 30 seconds instead of stalling it.
async Task Run(Func<Task> sample)
{
    Steps.Reset();
    await sample().WaitAsync(TimeSpan.FromSeconds(30));
}

const decimal Total100 = 50_500m; // The totals of orders 1 to 100: 10 + 20 + ... + 1,000.

await Run(async () =>
{
    long batches = await GettingStarted.FirstPipeline();
    Check(batches == 10, "first_pipeline saves 1,000 receipts in 10 batches");
    Check(Steps.Saved.Cast<List<Receipt>>().Sum(b => b.Count) == 1000, "first_pipeline saves every receipt");
});
await Run(async () =>
{
    long batches = await BeforeAfter.Plain();
    List<Receipt> receipts = Steps.Saved.Cast<List<Receipt>>().SelectMany(b => b).ToList();
    Check(batches == 10 && receipts.Count == 1000 && receipts.Select(r => r.OrderId).Order().SequenceEqual(Enumerable.Range(1, 1000)),
        "plain_pipeline does the same work as first_pipeline: 1,000 receipts in 10 batches");
});
await Run(async () =>
{
    long saved = await GettingStarted.FilterAndTransform();
    Check(saved == 900 && Steps.Saved.Count == 900, "filter_transform skips the 100 test orders");
});

await Run(async () =>
{
    (long count, decimal total) = await Reading.ReadAll();
    Check(count == 100 && total == Total100, "read_all counts and totals every order");
});
await Run(async () => Check(await Reading.ReadAllAsync() == 100 && Steps.Saved.Count == 100, "read_all_async"));
await Run(async () => Check(await Reading.ReadAllWithIndex() == 100, "read_all_index"));
await Run(async () => Check(await Reading.ReadConcurrently() == 100 && Steps.Saved.Count == 100, "read_concurrently"));
await Run(async () => Check(await Reading.AsAsyncEnumerable() == 100, "async_enumerable"));
await Run(async () =>
{
    List<Order> orders = await Reading.ToList();
    Check(orders.Count == 100 && orders.Select(o => o.Id).SequenceEqual(Enumerable.Range(1, 100)), "to_list keeps the order");
});
await Run(async () => Check(await Reading.ReadUntilCancelled() == 10, "read_until_cancelled returns the count, without throwing"));

await Run(async () => Check(await Writing.ToChannel() == 100, "to_channel"));
await Run(async () =>
{
    (long written, long read) = await Writing.WriteAll();
    Check(written == 100 && read == 100, "write_all");
});
await Run(async () => Check(await Writing.Source() == 100, "source"));
await Run(async () => Check(await Writing.SourceAsync() == 100 && Steps.Saved.Count == 100, "source_async"));
await Run(async () => Check(await Writing.WriteConcurrently() == 100, "write_concurrently"));

await Run(async () => Check(await Pipelines.Pipe() == 100, "pipe"));
await Run(async () => Check(await Pipelines.PipeAsync() == 100, "pipe_async"));
await Run(async () => Check(await Pipelines.TaskPipeAsync() == 100, "task_pipe_async"));
await Run(async () =>
{
    (long real, long test) = await Pipelines.PipeFilter();
    Check(real == 90 && test == 10, "pipe_filter splits 90 real and 10 test orders");
});
await Run(async () => Check(await Pipelines.FilterAndTransform() == 50, "filter_transform_readers"));
await Run(async () => Check(await Pipelines.OfType() == 2, "of_type"));

await Run(async () => Check((await Batching.Batch()).SequenceEqual([100, 100, 50]), "batch releases 100, 100, 50"));
await Run(async () => Check((await Batching.BatchWithTimeout()).SequenceEqual([30]), "batch_timeout releases the partial batch"));
await Run(async () => Check((await Batching.ForceBatch()).SequenceEqual([30]), "force_batch releases the partial batch"));
await Run(async () => Check(await Batching.BatchAsMemory() == 250 * 251 / 2 * 10m, "batch_as_memory"));
await Run(async () => Check(await Batching.Join() == 250, "join"));
await Run(async () => Check(await Batching.Merge() == 80, "merge"));

// The completion page states these behaviors; these checks keep it true.
await Run(async () =>
{
    Exception? caught = await Completion.StepFails();
    Check(caught is AggregateException { InnerException: InvalidOperationException { Message: "Card declined." } },
        "step_fails: the reader gets an AggregateException wrapping the step's exception");
});
await Run(async () =>
{
    (Exception? caught, Exception? cause) = await Completion.StepFailsTwoStagesUp();
    Check(caught is AggregateException { InnerException: AggregateException { InnerException: InvalidOperationException } },
        "step_fails_flatten: two Pipe stages wrap the step's exception twice");
    Check(cause is InvalidOperationException { Message: "Card declined." }, "step_fails_flatten: Flatten finds the step's exception");
});
await Run(async () =>
{
    (long read, int left, Exception? caught, TaskStatus status) = await Completion.PipeCancelled();
    Check(caught is null && status == TaskStatus.RanToCompletion && read + left == 100 && left > 0,
        "pipe_cancelled: the output completes normally and the unread orders stay in the source");
});
await Run(async () =>
{
    Exception? caught = await Completion.PropagateCompletion();
    Check(caught is AggregateException { InnerException: InvalidOperationException { Message: "Upstream failed." } },
        "propagate_completion: the target fails with an AggregateException wrapping the source's exception");
});

// The completion page says which closed writers ThrowIfClosed detects; these checks keep that true.
{
    var completed = Channel.CreateUnbounded<int>();
    completed.Writer.Complete();
    Check(Throws<ChannelClosedException>(() => completed.Writer.ThrowIfClosed()), "ThrowIfClosed throws for a writer completed normally");

    var faulted = Channel.CreateUnbounded<int>();
    faulted.Writer.Complete(new InvalidOperationException());
    Check(!Throws<ChannelClosedException>(() => faulted.Writer.ThrowIfClosed()), "ThrowIfClosed does not detect a writer completed with an exception");
}

// Behaviors the guide states without a sample of its own.
{
    // A concurrent read whose token is cancelled part-way.
    var channel = Channel.CreateUnbounded<int>();
    await channel.Writer.WriteAll(Enumerable.Range(1, 1000), complete: true);
    using var cancel = new CancellationTokenSource();
    Exception? caught = null;
    long read = -1;
    try
    {
        read = await channel.Reader.ReadAllConcurrentlyAsync(4, async i =>
        {
            if (i == 20) await cancel.CancelAsync();
            await Task.Delay(1);
        }, cancel.Token);
    }
    catch (Exception ex) { caught = ex; }
    Check(caught is null && read is > 0 and < 1000, "a concurrent read (maxConcurrency above 1) whose token is cancelled returns the count without throwing");

    // A failing step in a concurrent read.
    Exception? readFailure = null;
    try
    {
        await Enumerable.Range(1, 100).ToChannel()
            .ReadAllConcurrentlyAsync(4, i => i == 42 ? throw new InvalidOperationException("z") : ValueTask.CompletedTask);
    }
    catch (Exception ex) { readFailure = ex; }
    Check(readFailure is AggregateException { InnerException: InvalidOperationException { Message: "z" } },
        "a concurrent read (maxConcurrency above 1) throws an AggregateException wrapping the step's exception");

    // A failing step in a Pipe with maxConcurrency 4.
    Exception? pipeFailure = null;
    try
    {
        await Enumerable.Range(1, 100).ToChannel()
            .Pipe(4, i => i == 42 ? throw new InvalidOperationException("x") : i)
            .ReadAll(_ => { });
    }
    catch (Exception ex) { pipeFailure = ex; }
    Check(pipeFailure is AggregateException { InnerException: AggregateException { InnerException: InvalidOperationException } },
        "a Pipe with maxConcurrency above 1 wraps the step's exception in two AggregateExceptions");

    // Waiting to write to a channel completed with an exception.
    var faulted = Channel.CreateUnbounded<int>();
    faulted.Writer.Complete(new InvalidOperationException("y"));
    Exception? waitFailure = null;
    try { await faulted.Writer.WaitToWriteAndThrowIfClosedAsync(); }
    catch (Exception ex) { waitFailure = ex; }
    Check(waitFailure is InvalidOperationException { Message: "y" },
        "WaitToWriteAndThrowIfClosedAsync on a writer completed with an exception throws that exception");
}

Console.WriteLine($"{checks} checks passed.");

static bool Throws<TException>(Action action) where TException : Exception
{
    try { action(); return false; }
    catch (TException) { return true; }
}
