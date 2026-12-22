using System.Diagnostics;
using FenoUpdater.Core.Catalogs;

namespace FenoUpdater.Windows.Catalogs;

/// <summary>
/// Extracts cabinets with the system's own <c>%SystemRoot%\System32\expand.exe</c>, after checking
/// every entry name and the total size with <see cref="CabDirectory"/> (expand.exe itself is not
/// trusted to refuse "..\" or absolute names). The cabinet is held open against writers from the
/// check until extraction ends, so the file that was checked is the file that is expanded.
/// </summary>
public sealed class ExpandCabExtractor : ICabExtractor
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    public async Task<ExtractedCab> ExtractAsync(string cabPath, string workDirectory, long maxTotalBytes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cabPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workDirectory);
        var cab = Path.GetFullPath(cabPath);

        var hold = new FileStream(cab, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using (hold.ConfigureAwait(false))
        {
            var entries = CabDirectory.Read(hold);
            CabDirectory.EnsureSafe(entries, maxTotalBytes);

            var destination = Path.Combine(Path.GetFullPath(workDirectory), "cab-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(destination);
            try
            {
                await RunExpandAsync(cab, destination, cancellationToken).ConfigureAwait(false);
                var files = Directory.GetFiles(destination, "*", SearchOption.AllDirectories);
                if (files.Length != entries.Count || files.Any(f => File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)))
                {
                    throw new InvalidDataException(
                        $"{Path.GetFileName(cab)} did not extract as listed: expected [{string.Join(", ", entries.Select(e => e.Name))}], got [{string.Join(", ", files.Select(Path.GetFileName))}].");
                }

                return new ExtractedCab(destination, entries, files);
            }
            catch
            {
                TryDelete(destination);
                throw;
            }
        }
    }

    private static async Task RunExpandAsync(string cab, string destination, CancellationToken cancellationToken)
    {
        // Full path to the system binary: never resolved through PATH or the current directory.
        var expand = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "expand.exe");
        var startInfo = new ProcessStartInfo(expand)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add(cab);
        startInfo.ArgumentList.Add("-F:*");
        startInfo.ArgumentList.Add(destination);

        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("expand.exe did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            await Task.WhenAll(stdout, stderr).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // Already exited.
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException($"expand.exe did not finish within {Timeout}.");
            }

            throw;
        }

        if (process.ExitCode != 0)
        {
            throw new CatalogIntegrityException($"expand.exe failed on {Path.GetFileName(cab)} (exit code {process.ExitCode}).");
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best effort: a leftover temp folder must not hide the real error.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
