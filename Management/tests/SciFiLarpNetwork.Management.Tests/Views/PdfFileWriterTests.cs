using SciFiLarpNetwork.Management.Views.LarpEvents;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class PdfFileWriterTests : IDisposable
{
    private static readonly byte[] OldPdf = "%PDF-old-access-cards-that-still-work"u8.ToArray();
    private static readonly byte[] NewPdf = "%PDF-new"u8.ToArray();

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("scifilarp-pdf-writer-tests-");

    private string PdfPath => Path.Combine(_root.FullName, "access-cards.pdf");

    public void Dispose()
    {
        AllowDeletion();
        _root.Delete(recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task NewFileHoldsThePdf()
    {
        await new PdfFileWriter(PdfPath).WriteAsync(() => Task.FromResult(NewPdf));

        Assert.Equal(NewPdf, await File.ReadAllBytesAsync(PdfPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task LongerOldFileIsReplacedByExactlyThePdf()
    {
        await File.WriteAllBytesAsync(PdfPath, OldPdf, TestContext.Current.CancellationToken);

        await new PdfFileWriter(PdfPath).WriteAsync(() => Task.FromResult(NewPdf));

        Assert.Equal(NewPdf, await File.ReadAllBytesAsync(PdfPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FailedPrintKeepsAnExistingFile()
    {
        await File.WriteAllBytesAsync(PdfPath, OldPdf, TestContext.Current.CancellationToken);

        await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(FailingPrint));

        Assert.Equal(OldPdf, await File.ReadAllBytesAsync(PdfPath, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FailedPrintRemovesAFileItCreated()
    {
        await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(FailingPrint));

        Assert.False(File.Exists(PdfPath));
    }

    [Fact]
    public async Task FailedPrintIsRethrown()
    {
        var failure = await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(FailingPrint));

        Assert.IsType<HttpRequestException>(failure);
    }

    [Fact]
    public async Task FailedCleanupKeepsThePrintFailure()
    {
        var failure = await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(() =>
        {
            BlockDeletion();
            return FailingPrint();
        }));

        Assert.IsType<HttpRequestException>(failure);
    }

    [Fact]
    public async Task LockedFileFailsBeforePrinting()
    {
        await File.WriteAllBytesAsync(PdfPath, OldPdf, TestContext.Current.CancellationToken);
        var printed = false;
        await using (new FileStream(PdfPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(() =>
            {
                printed = true;
                return Task.FromResult(NewPdf);
            }));
        }

        Assert.False(printed);
    }

    [Fact]
    public async Task LockedFileIsAnIOFailure()
    {
        await File.WriteAllBytesAsync(PdfPath, OldPdf, TestContext.Current.CancellationToken);
        Exception? failure;
        await using (new FileStream(PdfPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            failure = await Record.ExceptionAsync(() => new PdfFileWriter(PdfPath).WriteAsync(() => Task.FromResult(NewPdf)));
        }

        Assert.IsAssignableFrom<IOException>(failure);
    }

    /// <summary>Makes deleting the PDF fail: Windows refuses to delete a read-only file, Linux a file in a read-only folder.</summary>
    private void BlockDeletion()
    {
        if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(PdfPath, FileAttributes.ReadOnly);
        }
        else
        {
            File.SetUnixFileMode(_root.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }
    }

    private void AllowDeletion()
    {
        if (OperatingSystem.IsWindows())
        {
            if (File.Exists(PdfPath))
            {
                File.SetAttributes(PdfPath, FileAttributes.Normal);
            }
        }
        else
        {
            File.SetUnixFileMode(_root.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private static Task<byte[]> FailingPrint() =>
        Task.FromException<byte[]>(new HttpRequestException("The server refused the print."));
}
