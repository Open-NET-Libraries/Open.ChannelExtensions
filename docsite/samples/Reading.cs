using static Samples.Steps;

namespace Samples;

public static class Reading
{
    public static async Task<(long Count, decimal Total)> ReadAll()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region read_all
        decimal total = 0;
        long count = await reader.ReadAll(order => total += order.Total);
        #endregion
        return (count, total);
    }

    public static async Task<long> ReadAllAsync()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region read_all_async
        long count = await reader.ReadAllAsync(async order =>
        {
            Receipt receipt = await ChargeAsync(order);
            await SaveAsync(receipt);
        });
        #endregion
        return count;
    }

    public static async Task<long> ReadAllWithIndex()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region read_all_index
        long count = await reader.ReadAll((order, index) =>
            Console.WriteLine($"#{index}: order {order.Id}"));
        #endregion
        return count;
    }

    public static async Task<long> ReadConcurrently()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region read_concurrently
        long count = await reader.ReadAllConcurrentlyAsync(
            maxConcurrency: 4,
            async order => await SaveAsync(await ChargeAsync(order)));
        #endregion
        return count;
    }

    public static async Task<int> AsAsyncEnumerable()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region async_enumerable
        int count = 0;
        await foreach (Order order in reader.AsAsyncEnumerable())
            count++;
        #endregion
        return count;
    }

    public static async Task<List<Order>> ToList()
    {
        ChannelReader<Order> reader = Orders(100).ToChannel();
        #region to_list
        List<Order> orders = await reader.ToListAsync();
        #endregion
        return orders;
    }

    public static async Task<long> ReadUntilCancelled()
    {
        var channel = Channel.CreateUnbounded<Order>();
        await channel.Writer.WriteAll(Orders(10));
        using var stop = new CancellationTokenSource();
        Task stopLater = Task.Run(async () =>
        {
            while (channel.Reader.Count > 0) await Task.Delay(5);
            await stop.CancelAsync();
        });
        #region read_until_cancelled
        // Reads until the token is cancelled, then returns how many were read.
        // Never throws OperationCanceledException.
        long count = await channel.Reader.ReadUntilCancelled(stop.Token, Save);
        #endregion
        await stopLater;
        return count;
    }
}
