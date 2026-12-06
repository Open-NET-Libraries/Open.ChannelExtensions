using static Samples.Steps;

namespace Samples;

public static class Writing
{
    public static async Task<long> ToChannel()
    {
        #region to_channel
        // Writes the orders in the background and completes the channel after the last one.
        ChannelReader<Order> reader = Orders(100).ToChannel(capacity: 10, singleReader: true);
        #endregion
        return await reader.ReadAll(Save);
    }

    public static async Task<(long Written, long Read)> WriteAll()
    {
        #region write_all
        var channel = Channel.CreateBounded<Order>(10);

        // Start writing; with a bounded channel this waits whenever the channel is full.
        ValueTask<long> writing = channel.Writer.WriteAll(Orders(100), complete: true);

        long read = await channel.Reader.ReadAll(Save);
        long written = await writing;
        #endregion
        return (written, read);
    }

    public static async Task<long> Source()
    {
        #region source
        long saved = await Channel
            .CreateBounded<Order>(10)
            .Source(Orders(100))
            .ReadAll(Save);
        #endregion
        return saved;
    }

    public static async Task<long> SourceAsync()
    {
        #region source_async
        // Up to four charges run at once; each receipt is written as soon as its charge finishes.
        long saved = await Channel
            .CreateBounded<Receipt>(10)
            .SourceAsync(maxConcurrency: 4, Orders(100).Select(ChargeAsync))
            .ReadAll(Save);
        #endregion
        return saved;
    }

    public static async Task<long> WriteConcurrently()
    {
        var channel = Channel.CreateUnbounded<Receipt>();
        #region write_concurrently
        Task<long> writing = channel.Writer.WriteAllConcurrentlyAsync(
            maxConcurrency: 4,
            Orders(100).Select(order => ChargeAsync(order).AsTask()),
            complete: true);
        #endregion
        long read = await channel.Reader.ReadAll(Save);
        return await writing == read ? read : -1;
    }
}
