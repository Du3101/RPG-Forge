using System.Text;
using RpgForge.Domain.Common;

namespace RpgForge.Infrastructure.Persistence;

public static class AtomicFileWriter
{
    public static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static Result WriteTextAtomically(string targetPath, string content, bool createBackup = true)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            return Result.Failure(ErrorCode.ProjectDirectoryInvalid);
        }

        string? tempPath = null;

        try
        {
            var fullTargetPath = Path.GetFullPath(targetPath);
            var directory = Path.GetDirectoryName(fullTargetPath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return Result.Failure(ErrorCode.ProjectDirectoryInvalid);
            }

            Directory.CreateDirectory(directory);

            if (File.Exists(fullTargetPath) && File.GetAttributes(fullTargetPath).HasFlag(FileAttributes.ReadOnly))
            {
                return Result.Failure(ErrorCode.SaveFailedPermission);
            }

            // Validate UTF-8 serialization fully in memory before touching disk.
            var bytes = Utf8NoBom.GetBytes(content);
            tempPath = $"{fullTargetPath}.tmp.{Guid.NewGuid():N}";

            using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.WriteThrough))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            if (createBackup && File.Exists(fullTargetPath))
            {
                var backupPath = $"{fullTargetPath}.bak";
                if (File.Exists(backupPath))
                {
                    var existingBackupAttrs = File.GetAttributes(backupPath);
                    if (existingBackupAttrs.HasFlag(FileAttributes.ReadOnly))
                    {
                        File.SetAttributes(backupPath, existingBackupAttrs & ~FileAttributes.ReadOnly);
                    }
                }

                File.Copy(fullTargetPath, backupPath, overwrite: true);
                var copiedBackupAttrs = File.GetAttributes(backupPath);
                if (copiedBackupAttrs.HasFlag(FileAttributes.ReadOnly))
                {
                    File.SetAttributes(backupPath, copiedBackupAttrs & ~FileAttributes.ReadOnly);
                }
            }

            File.Move(tempPath, fullTargetPath, overwrite: true);
            tempPath = null;
            return Result.Success();
        }
        catch (UnauthorizedAccessException)
        {
            return Result.Failure(ErrorCode.SaveFailedPermission);
        }
        catch (IOException ex) when (IsDiskFull(ex))
        {
            return Result.Failure(ErrorCode.SaveFailedDiskFull);
        }
        catch (IOException)
        {
            return Result.Failure(ErrorCode.SaveFailedIo);
        }
        finally
        {
            if (tempPath is not null)
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Best-effort cleanup of temp file.
                }
            }
        }
    }

    private static bool IsDiskFull(IOException ex)
    {
        const int ErrorHandleDiskFull = 0x27;
        const int ErrorDiskFull = 0x70;
        var win32Code = ex.HResult & 0xFFFF;
        return win32Code is ErrorHandleDiskFull or ErrorDiskFull;
    }
}
