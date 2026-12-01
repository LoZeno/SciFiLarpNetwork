namespace SciFiLarpNetwork.Backend.Infrastructure.Catalogs;

/// <summary>Why an uploaded catalog picture was refused; each catalog maps it to its own outcome.</summary>
internal enum ImageRefusal
{
    TooLarge,
    Invalid,
    DimensionsTooLarge
}
