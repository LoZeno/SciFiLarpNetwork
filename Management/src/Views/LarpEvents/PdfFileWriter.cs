namespace SciFiLarpNetwork.Management.Views.LarpEvents;

/// <summary>
/// Saves a PDF that is made only after the file is chosen, such as printed access cards whose codes change on the
/// server. The file is locked before <c>print</c> runs but emptied only once the PDF arrives: a file open in another
/// program fails before anything is printed, a failed print keeps an existing file's content, and a file this writer
/// created is removed again.
/// </summary>
public sealed class PdfFileWriter(string path)
{
    /// <exception cref="IOException">The file cannot be opened or written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file or its folder cannot be written.</exception>
    public async Task WriteAsync(Func<Task<byte[]>> print)
    {
        var existed = File.Exists(path);
        await using var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        byte[] pdf;
        try
        {
            pdf = await print();
        }
        catch
        {
            await stream.DisposeAsync();
            if (!existed)
            {
                TryDelete();
            }

            throw;
        }

        stream.SetLength(0);
        await stream.WriteAsync(pdf);
    }

    private void TryDelete()
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            // A scanner or sync client may hold the new file. The empty file stays, because the print's own failure
            // must reach the caller: it tells whether the codes changed.
        }
    }
}
