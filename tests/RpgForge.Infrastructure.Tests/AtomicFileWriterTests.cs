using RpgForge.Domain.Common;
using RpgForge.Infrastructure.Persistence;
using Xunit;

namespace RpgForge.Infrastructure.Tests;

public sealed class AtomicFileWriterTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"rpgforge-atomic-{Guid.NewGuid():N}");

    public AtomicFileWriterTests() => Directory.CreateDirectory(_tempDir);

    [Fact]
    public void WriteTextAtomically_CreatesFileAndBackupOnOverwrite_WithoutTempLeftovers()
    {
        var path = Path.Combine(_tempDir, "project.json");

        var first = AtomicFileWriter.WriteTextAtomically(path, "{\"v\":1}");
        Assert.True(first.IsSuccess);
        Assert.Equal("{\"v\":1}", File.ReadAllText(path));
        Assert.False(File.Exists($"{path}.bak"));

        var second = AtomicFileWriter.WriteTextAtomically(path, "{\"v\":2}");
        Assert.True(second.IsSuccess);
        Assert.Equal("{\"v\":2}", File.ReadAllText(path));
        Assert.Equal("{\"v\":1}", File.ReadAllText($"{path}.bak"));
        Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp.*"));
    }

    [Fact]
    public void WriteTextAtomically_WhenTargetIsReadOnly_ReturnsPermissionFailureAndPreservesOriginal()
    {
        var path = Path.Combine(_tempDir, "readonly.json");
        File.WriteAllText(path, "original");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        try
        {
            var result = AtomicFileWriter.WriteTextAtomically(path, "updated", createBackup: false);
            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorCode.SaveFailedPermission, result.Error?.Code);
            Assert.Equal("original", File.ReadAllText(path));
            Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp.*"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }
    }

    [Fact]
    public void WriteTextAtomically_WithBackup_WhenTargetIsReadOnlyThenRestored_RecoversCleanly()
    {
        var path = Path.Combine(_tempDir, "recover.json");
        var backupPath = $"{path}.bak";
        File.WriteAllText(path, "{\"v\":1}");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        try
        {
            var failed = AtomicFileWriter.WriteTextAtomically(path, "{\"v\":2}", createBackup: true);
            Assert.False(failed.IsSuccess);
            Assert.Equal(ErrorCode.SaveFailedPermission, failed.Error?.Code);
            Assert.Equal("{\"v\":1}", File.ReadAllText(path));
            Assert.False(File.Exists(backupPath));
            Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp.*"));
        }
        finally
        {
            File.SetAttributes(path, FileAttributes.Normal);
        }

        var recovered = AtomicFileWriter.WriteTextAtomically(path, "{\"v\":2}", createBackup: true);
        Assert.True(recovered.IsSuccess);
        Assert.Equal("{\"v\":2}", File.ReadAllText(path));
        Assert.Equal("{\"v\":1}", File.ReadAllText(backupPath));
        Assert.False(File.GetAttributes(backupPath).HasFlag(FileAttributes.ReadOnly));
        Assert.Empty(Directory.GetFiles(_tempDir, "*.tmp.*"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            foreach (var file in Directory.GetFiles(_tempDir, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
