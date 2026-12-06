using static Samples.Steps;

namespace Samples;

public static class Completion
{
    /// <summary>A step that fails for one order. Returns what the caller sees.</summary>
    public static async Task<Exception?> StepFails()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        Exception? caught = null;
        #region step_fails
        ChannelReader<Receipt> receipts = orders.Pipe(order =>
            order.Id == 42
                ? throw new InvalidOperationException("Card declined.")
                : Charge(order));

        try
        {
            await receipts.ReadAll(Save);
        }
        catch (Exception ex)
        {
            caught = ex; // The step's exception reaches whoever reads the end of the pipeline.
        }
        #endregion
        return caught;
    }

    /// <summary>A step fails in the first of two Pipe stages. Returns what the caller sees.</summary>
    public static async Task<(Exception? Caught, Exception? Cause)> StepFailsTwoStagesUp()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        Exception? caught = null;
        Exception? cause = null;
        #region step_fails_flatten
        try
        {
            await orders
                .Pipe(order => order.Id == 42 ? throw new InvalidOperationException("Card declined.") : Charge(order))
                .Pipe(receipt => receipt.Total)
                .ReadAll(Save);
        }
        catch (AggregateException ex)
        {
            // Each Pipe stage the failure passed through wrapped it once more.
            cause = ex.Flatten().InnerExceptions[0]; // The InvalidOperationException.
            caught = ex;
        }
        #endregion
        return (caught, cause);
    }

    /// <summary>A pipe whose token is cancelled. Returns how many were read, and what the reader saw.</summary>
    public static async Task<(long Read, int LeftInSource, Exception? Caught, TaskStatus Status)> PipeCancelled()
    {
        var channel = Channel.CreateUnbounded<Order>();
        await channel.Writer.WriteAll(Orders(100));
        ChannelReader<Order> orders = channel.Reader;
        using var cancel = new CancellationTokenSource();
        await cancel.CancelAsync(); // Cancelled before the pipe starts, so the result never depends on timing.
        CancellationToken token = cancel.Token;
        long read = 0;
        Exception? caught = null;
        try
        {
            #region pipe_cancelled
            ChannelReader<Receipt> receipts = orders.Pipe(Charge, cancellationToken: token);

            // After the token is cancelled, the pipe stops taking orders and completes
            // receipts normally: this read ends without an exception.
            read = await receipts.ReadAll(Save);
            #endregion
            return (read, orders.Count, caught, receipts.Completion.Status);
        }
        catch (Exception ex)
        {
            caught = ex;
            return (read, orders.Count, caught, TaskStatus.Faulted);
        }
    }

    public static async Task<Exception?> PropagateCompletion()
    {
        var source = Channel.CreateUnbounded<Order>();
        var target = Channel.CreateUnbounded<Order>();
        #region propagate_completion
        // When source completes (with or without an error), target completes the same way.
        source.Reader.PropagateCompletion(target.Writer);
        #endregion
        source.Writer.Complete(new InvalidOperationException("Upstream failed."));
        try { await target.Reader.Completion; }
        catch (Exception ex) { return ex; }
        return null;
    }
}
