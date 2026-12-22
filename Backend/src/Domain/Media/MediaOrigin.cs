namespace SciFiLarpNetwork.Backend.Domain.Media;

/// <summary>
/// The feature a media item was uploaded from. It never limits where an item is used; the feature whose content uses it
/// is a <see cref="MediaUser"/>. No origin is zero, so an origin that was never set is not a valid one.
/// </summary>
public enum MediaOrigin
{
    News = 1,
    Datapads = 2,
    Messages = 3
}
