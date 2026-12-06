using System.Buffers;
using static Samples.Steps;

namespace Samples;

public static class Batching
{
    public static async Task<List<int>> Batch()
    {
        ChannelReader<Order> orders = Orders(250).ToChannel();
        var sizes = new List<int>();
        #region batch
        // 250 orders give batches of 100, 100 and 50: the last batch is
        // released when the source completes.
        await orders
            .Batch(100)
            .ReadAllAsync(async (List<Order> batch) =>
            {
                sizes.Add(batch.Count);
                await SaveAsync(batch);
            });
        #endregion
        return sizes;
    }

    public static async Task<List<int>> BatchWithTimeout()
    {
        var channel = Channel.CreateUnbounded<Order>();
        var sizes = new List<int>();
        #region batch_timeout
        // A partial batch is released once it has waited 100 ms for more items.
        Task saving = channel.Reader
            .Batch(100)
            .WithTimeout(TimeSpan.FromMilliseconds(100))
            .ReadAll(batch => sizes.Add(batch.Count))
            .AsTask();
        #endregion

        await channel.Writer.WriteAll(Orders(30));
        while (sizes.Count == 0) await Task.Delay(10);
        channel.Writer.Complete();
        await saving;
        return sizes;
    }

    public static async Task<List<int>> ForceBatch()
    {
        var channel = Channel.CreateUnbounded<Order>();
        var sizes = new List<int>();
        #region force_batch
        BatchingChannelReader<Order, List<Order>> batches = channel.Reader.Batch(100);
        Task saving = batches.ReadAll(batch => sizes.Add(batch.Count)).AsTask();

        await channel.Writer.WriteAll(Orders(30));
        batches.ForceBatch(); // Releases the 30 waiting orders now.
        #endregion

        while (sizes.Count == 0) await Task.Delay(10);
        channel.Writer.Complete();
        await saving;
        return sizes;
    }

    public static async Task<decimal> BatchAsMemory()
    {
        ChannelReader<Order> orders = Orders(250).ToChannel();
        decimal total = 0;
        #region batch_as_memory
        // Each batch is rented from a pool: dispose it when you are done with it.
        await orders
            .BatchAsMemory(100)
            .ReadAll(owner =>
            {
                using (owner)
                {
                    foreach (Order order in owner.Memory.Span)
                        total += order.Total;
                }
            });
        #endregion
        return total;
    }

    public static async Task<long> Join()
    {
        ChannelReader<List<Order>> batches = Orders(250).Chunk(100).Select(c => c.ToList()).ToChannel();
        #region join
        // The opposite of Batch: one channel of orders again.
        ChannelReader<Order> orders = batches.Join();
        #endregion
        return await orders.ReadAll(Save);
    }

    public static async Task<long> Merge()
    {
        ChannelReader<Order> web = Orders(50).ToChannel();
        ChannelReader<Order> phone = Orders(30).ToChannel();
        #region merge
        // Reads from each source in turn; completes when every source has completed.
        ChannelReader<Order> all = web.Merge(phone);
        #endregion
        return await all.ReadAll(Save);
    }
}
