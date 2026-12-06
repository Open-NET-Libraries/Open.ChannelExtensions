using static Samples.Steps;

namespace Samples;

public static class GettingStarted
{
    /// <summary>The first scene of the banner: charge 1,000 orders, four at a time, and save the receipts 100 at a time.</summary>
    public static async Task<long> FirstPipeline()
    {
        #region first_pipeline
        long batches = await Orders(1000)
            .ToChannel(capacity: 100, singleReader: true)
            .PipeAsync(maxConcurrency: 4, ChargeAsync, capacity: 100)
            .Batch(100)
            .ReadAllAsync(SaveAsync);
        #endregion
        return batches;
    }

    /// <summary>The second scene of the banner: skip the test orders, charge the rest, and save each receipt.</summary>
    public static async Task<long> FilterAndTransform()
    {
        #region filter_transform
        long saved = await Orders(1000)
            .ToChannel()
            .Filter(order => !order.IsTest)
            .Transform(Charge)
            .ReadAll(Save);
        #endregion
        return saved;
    }
}
