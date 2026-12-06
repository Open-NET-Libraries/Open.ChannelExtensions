# Batching and joining

## Batch

[!code-csharp[](../samples/Batching.cs#batch)]

`Batch(n)` returns a reader of `List<T>`. A batch is released when it has `n` items, or when the source completes (then it holds whatever is left). `BatchToQueues` gives `Queue<T>` batches instead.

## Releasing a partial batch

A batch that never fills would wait for the source to complete. To release it sooner, set a timeout:

[!code-csharp[](../samples/Batching.cs#batch_timeout)]

The timer starts when a batch gets its first item. When it runs out, the batch is released with whatever it holds. Or release it yourself:

[!code-csharp[](../samples/Batching.cs#force_batch)]

`ForceBatch` returns `false` if there was nothing to release.

## Pooled batches

`BatchAsMemory` rents each batch from `MemoryPool<T>.Shared` instead of allocating a list. Each batch is an `IMemoryOwner<T>`; dispose it when you are done, or the memory is not returned to the pool:

[!code-csharp[](../samples/Batching.cs#batch_as_memory)]

## Join

The opposite of `Batch`: a reader of batches becomes a reader of items.

[!code-csharp[](../samples/Batching.cs#join)]

`Join` accepts readers of `List<T>`, `Queue<T>`, `IList<T>`, `ICollection<T>`, `T[]`, `IMemoryOwner<T>` (each is disposed after its items are read) and `IAsyncEnumerable<T>`. For `List<T>`, `Queue<T>`, `IList<T>` and `ICollection<T>`, an optional `recycler` is called with each batch once its items have been copied out, so you can return it to a pool.

## Merge

Reads several channels as one:

[!code-csharp[](../samples/Batching.cs#merge)]

`Merge` takes items from each source in turn. Its `Completion` finishes when every source's has, and fails as soon as one source's fails.
