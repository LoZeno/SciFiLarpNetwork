namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>The folder the user chose for a print's files.</summary>
public interface IEventPrintFolder
{
    /// <summary>Saves <paramref name="pdf"/> as <paramref name="fileName"/>, replacing a file of that name.</summary>
    Task SaveAsync(string fileName, byte[] pdf);
}
