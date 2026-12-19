using ExtendFile.Noctua.Infrastructure.Services.Execution;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class RobustDirectoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "noctua-robust-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => RobustDirectory.TryDelete(_root);

    [Fact]
    public void A_folder_with_read_only_files_is_removed_entirely()
    {
        var objects = Path.Combine(_root, ".git", "objects", "ab");
        Directory.CreateDirectory(objects);
        var file = Path.Combine(objects, "cdef");
        File.WriteAllText(file, "x");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        Assert.Null(RobustDirectory.TryDelete(_root));
        Assert.False(Directory.Exists(_root));
    }

    [Fact]
    public void A_missing_folder_is_not_an_error()
        => Assert.Null(RobustDirectory.TryDelete(_root));

    [Fact]
    public void A_file_in_use_is_retried_and_reported_without_throwing()
    {
        if (!OperatingSystem.IsWindows())
            return;     // fora do Windows um arquivo aberto não impede a remoção

        Directory.CreateDirectory(_root);
        using var open = new FileStream(Path.Combine(_root, "aberto.txt"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        var problem = RobustDirectory.TryDelete(_root, attempts: 2, delay: TimeSpan.FromMilliseconds(10));

        Assert.NotNull(problem);
        Assert.True(Directory.Exists(_root));
    }

    [Fact]
    public void A_symbolic_link_is_not_followed_when_clearing_attributes()
    {
        if (OperatingSystem.IsWindows())
            return;     // criar link simbólico no Windows exige privilégio

        var outside = Path.Combine(Path.GetTempPath(), "noctua-outside-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        var keep = Path.Combine(outside, "fica.txt");
        File.WriteAllText(keep, "x");
        try
        {
            Directory.CreateDirectory(_root);
            Directory.CreateSymbolicLink(Path.Combine(_root, "link"), outside);

            Assert.Null(RobustDirectory.TryDelete(_root));
            Assert.True(File.Exists(keep));
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }
}
