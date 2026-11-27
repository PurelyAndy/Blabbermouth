using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ICSharpCode.SharpZipLib.BZip2;
using ICSharpCode.SharpZipLib.Tar;

namespace Blabbermouth.Data.Speech;

public sealed record DownloadableModel(string Name, string Url)
{
    private static readonly HttpClient Client = new();

    public static string DownloadedModelsFolder =>
        Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? Environment.CurrentDirectory,
            "downloaded-models");
    public static string TempFolder =>
        Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? Environment.CurrentDirectory,
            "temp");
    public string DirectoryPath => Path.Combine(DownloadedModelsFolder, Name);
    public bool IsPresent => Path.Exists(DirectoryPath);

    public Task DownloadAndExtractAsync(Action<float> progressCallback)
        => DownloadAndExtractAsync(progressCallback, CancellationToken.None);

    public async Task DownloadAndExtractAsync(Action<float> progressCallback, CancellationToken cancellationToken)
    {
        bool isZip = Url.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        bool isTarBz2 = Url.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase);

        string tempFilePath = Path.Combine(TempFolder,
            isZip ? $"{Name}.zip" :
            isTarBz2 ? $"{Name}.tar.bz2" :
            "Microsoft.VisualStudio.Services.VSIXPackage");

        using HttpResponseMessage response = await Client.GetAsync(Url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        long totalBytes = response.Content.Headers.ContentLength ?? -1;

        await using Stream contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using FileStream fileStream = new(tempFilePath,
            FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

        long downloadedBytes = 0;
        long lastBytes = 0;
        const long updateIntervalBytes = 1024 * 1024;

        byte[] buffer = new byte[8192];
        int bytesRead;
        while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            downloadedBytes += bytesRead;
            if (totalBytes <= 0) continue;

            if (downloadedBytes - lastBytes > updateIntervalBytes)
            {
                lastBytes = downloadedBytes;
                float progress = (float)downloadedBytes / totalBytes;
                progressCallback(progress);
            }
        }

        fileStream.Close();

        cancellationToken.ThrowIfCancellationRequested();

        if (isZip)
        {
            await ZipFile.ExtractToDirectoryAsync(fileStream.Name, DownloadedModelsFolder, true, cancellationToken);
        }
        else if (isTarBz2)
        {
            await using FileStream fs = File.OpenRead(fileStream.Name);
            await using BZip2InputStream bz2 = new(fs);

            var tar = TarArchive.CreateInputTarArchive(bz2, Encoding.UTF8);
            tar.ExtractContents(DownloadedModelsFolder);
            tar.Close();
        }
        else
        {
            string entryPrefix = $"extension/assets/stt/{Name}/";
            Directory.CreateDirectory(DirectoryPath);

            await using FileStream zipStream = File.OpenRead(fileStream.Name);
            await using ZipArchive archive = new(zipStream, ZipArchiveMode.Read);

            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!entry.FullName.StartsWith(entryPrefix, StringComparison.OrdinalIgnoreCase)) continue;

                string relativePath = entry.FullName[entryPrefix.Length..];
                string destinationPath = Path.Combine(DirectoryPath, relativePath);

                Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);

                await entry.ExtractToFileAsync(destinationPath, true, cancellationToken: cancellationToken);
            }
        }
        File.Delete(fileStream.Name);
    }
}