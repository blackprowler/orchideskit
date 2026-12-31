using Xunit;

namespace Orchideskit.Tests.Harness;

// Keep the same process-wide data directory isolation as IsolatedCollectionDefinition.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SidebarPhotoCollectionDefinition : ICollectionFixture<SidebarPhotoFixture>
{
    public const string Name = "Sidebar photo workflows";

    private SidebarPhotoCollectionDefinition() { }
}

// Repeated collectible unloads during sidebar Red coincided with crashes returning
// finalized glyph buffers to the array pool. Share only the isolated Skia assemblies.
// RunWithSetupAsync still owns a fresh headless session, window and directory per case.
public sealed class SidebarPhotoFixture : IDisposable
{
    internal MainPhotoSkia Renderer { get; } = new();

    public void Dispose() => Renderer.Unload();
}
