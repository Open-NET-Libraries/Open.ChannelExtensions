using static Samples.Steps;

namespace Samples;

/// <summary>
/// The first pipeline written twice: with System.Threading.Channels alone, and with the extensions
/// (GettingStarted.FirstPipeline). Both do the same work and pass completion and failures on;
/// Program.cs checks they save the same receipts in the same number of batches.
/// docsite/tools/count-region-lines.ps1 counts the lines of each region.
/// </summary>
public static class BeforeAfter
{
    public static async Task<long> Plain()
    {
        #region plain_pipeline
        var orders = Channel.CreateBounded<Order>(100);
        var receipts = Channel.CreateBounded<Receipt>(100);

        _ = Task.Run(async () =>
        {
            try
            {
                foreach (Order order in Orders(1000))
                    await orders.Writer.WriteAsync(order);
                orders.Writer.Complete();
            }
            catch (Exception ex) { orders.Writer.Complete(ex); }
        });

        Task[] chargers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            await foreach (Order order in orders.Reader.ReadAllAsync())
                await receipts.Writer.WriteAsync(await ChargeAsync(order));
        })).ToArray();

        _ = Task.WhenAll(chargers).ContinueWith(t => receipts.Writer.Complete(t.Exception));

        long batches = 0;
        var batch = new List<Receipt>(100);
        await foreach (Receipt receipt in receipts.Reader.ReadAllAsync())
        {
            batch.Add(receipt);
            if (batch.Count < 100) continue;
            await SaveAsync(batch);
            batches++;
            batch = new List<Receipt>(100);
        }

        if (batch.Count > 0)
        {
            await SaveAsync(batch);
            batches++;
        }
        #endregion
        return batches;
    }
}
