using System.Collections.Concurrent;

namespace Samples;

/// <summary>
/// Stand-ins for the work a real pipeline does (a web call, a database write).
/// They are not shown in the docs; the samples call them so that the code reads like an application.
/// </summary>
public sealed record Order(int Id, decimal Total, bool IsTest = false);

public sealed record Receipt(int OrderId, decimal Total);

public static class Steps
{
    /// <summary>Everything the "save" steps received, so Program.cs can check it.</summary>
    public static readonly ConcurrentQueue<object> Saved = new();

    public static IEnumerable<Order> Orders(int count)
        => Enumerable.Range(1, count).Select(i => new Order(i, i * 10m, IsTest: i % 10 == 0));

    public static async ValueTask<Receipt> ChargeAsync(Order order)
    {
        await Task.Delay(1).ConfigureAwait(false);
        return new Receipt(order.Id, order.Total);
    }

    public static Receipt Charge(Order order) => new(order.Id, order.Total);

    public static async ValueTask SaveAsync<T>(T item)
    {
        await Task.Yield();
        Saved.Enqueue(item!);
    }

    public static void Save<T>(T item) => Saved.Enqueue(item!);

    public static void Reset() => Saved.Clear();
}
