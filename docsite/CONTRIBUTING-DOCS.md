# Where documentation lives

Every push to `master` rebuilds and publishes the site (`.github/workflows/docs.yml`). Nothing generated is committed.

- **API reference:** XML doc comments (`///`) in the code. DocFX renders `summary`, `remarks`, `param`, `returns`, `exception`, `example`, `seealso`, `cref` and `inheritdoc`.
- **Code examples:** compiled samples in `docsite/samples/`, inside `#region name` ... `#endregion`. In an article use `[!code-csharp[](../samples/File.cs#name)]`. `Program.cs` runs every sample and checks what it produces: when an article states a behavior (an exception type, what cancellation does), add a check for it there.
- **Articles:** add a markdown file to `docsite/articles/` and one `- href: file.md` line to `docsite/articles/toc.yml` (the menu title is the file's first heading).
- **Namespace overview:** `docsite/api/overview/Open.ChannelExtensions.md` (`uid:` and `summary: *content` front matter).
- **Diagrams:** a standalone `.svg` in `docsite/images/`, colors as CSS variables with a dark palette under `prefers-color-scheme`, no external references.
- **README.md:** the root README is also the package page on nuget.org (the library's `.csproj` packs it). Absolute links only; its code blocks are copied from sample regions.
- **Hero banner:** `docsite/images/hero.svg`, directly under the README's H1 and on the landing page. Its alt text carries the tagline; never repeat the tagline as text next to it. The README links it by its absolute `raw.githubusercontent.com` URL, because nuget.org shows only images from allow-listed hosts. It paints its own background in a light and a dark palette, because nuget.org's page theme can differ from the operating system's.
- **Build locally:** `dotnet tool restore`, then `dotnet docfx docsite/docfx.json --serve`. Run the samples with `dotnet run --project docsite/samples/Samples.csproj`.
- **Links:** `docsite/tools/check-links.ps1` checks the built site and the README: every page, file and anchor must resolve, a README link must be absolute, a link into this repository's `master` branch (or the ref a pull request builds from) is checked against the checkout, and an external link fails the run only on a hard 404 or 410. Run it after the local build: `pwsh docsite/tools/check-links.ps1` (add `-SkipExternal` to skip the network).
- **Failures:** warnings are listed in the workflow summary and never block a deploy. A DocFX error, a sample that does not compile or fails its check, or a broken link does, and the live site stays as it was.
