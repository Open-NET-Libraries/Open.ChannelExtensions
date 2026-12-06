# Release notes

## 11.0.0

- **.NET 11 target.** The package now targets .NET Standard 2.0 and 2.1, .NET 6, 8, 9, 10 and 11.
- **Current dependencies.** Every dependency is updated to its newest version. On .NET Standard (including .NET Framework), the package now depends on the 11.0.0 `System.Threading.Channels` and `System.Collections.Immutable` packages.
- **No public API change.** Package validation checks the API against 10.0.0 on every pack.
- **Batching and joining readers no longer spin.** When their source had finished but not yet completed, `Batch`, `BatchToQueues`, `BatchAsMemory` and `Join` asked it for more items in a tight loop, using a full CPU core until the completion arrived. They now wait. On machines with few cores the spinning could slow everything else down for seconds ([#58](https://github.com/Open-NET-Libraries/Open.ChannelExtensions/pull/58)).

## Earlier versions

See the [version history on NuGet](https://www.nuget.org/packages/Open.ChannelExtensions#versions-body-tab) and the [commits on GitHub](https://github.com/Open-NET-Libraries/Open.ChannelExtensions/commits/master).
