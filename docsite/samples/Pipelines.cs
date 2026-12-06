using static Samples.Steps;

namespace Samples;

public static class Pipelines
{
    public static async Task<long> Pipe()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        #region pipe
        // Each stage gets its own channel; capacity bounds how far it may run ahead of the next.
        ChannelReader<Receipt> receipts = orders.Pipe(Charge, capacity: 10);
        #endregion
        return await receipts.ReadAll(Save);
    }

    public static async Task<long> PipeAsync()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        #region pipe_async
        ChannelReader<Receipt> receipts = orders.PipeAsync(
            maxConcurrency: 4,
            ChargeAsync,
            capacity: 10);
        #endregion
        return await receipts.ReadAll(Save);
    }

    public static async Task<long> TaskPipeAsync()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        #region task_pipe_async
        // For a step that returns Task<T> rather than ValueTask<T>.
        ChannelReader<Receipt> receipts = orders.TaskPipeAsync(
            maxConcurrency: 4,
            order => ChargeAsync(order).AsTask());
        #endregion
        return await receipts.ReadAll(Save);
    }

    public static async Task<(long Real, long Test)> PipeFilter()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        #region pipe_filter
        ChannelReader<Order> real = orders.PipeFilter(
            out ChannelReader<Order> test,
            capacity: 10,
            order => !order.IsTest);

        // Read both outputs: a full output channel stops the filter.
        ValueTask<long> realCount = real.ReadAll(Save);
        ValueTask<long> testCount = test.ReadAll(_ => { });
        #endregion
        return (await realCount, await testCount);
    }

    public static async Task<long> FilterAndTransform()
    {
        ChannelReader<Order> orders = Orders(100).ToChannel();
        #region filter_transform_readers
        // No new channel and no background task: each item is
        // filtered and transformed as the reader takes it.
        ChannelReader<int> ids = orders
            .Filter(order => order.Total > 500)
            .Transform(order => order.Id);
        #endregion
        return await ids.ReadAll(Save);
    }

    public static async Task<long> OfType()
    {
        ChannelReader<object> mixed = new object[] { 1, "two", 3, "four" }.ToChannel();
        #region of_type
        ChannelReader<string> words = mixed.OfType<object, string>();
        #endregion
        return await words.ReadAll(Save);
    }
}
