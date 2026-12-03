namespace SciFiLarpNetwork.Backend.Domain.Media;

/// <summary>
/// The feature a media item was uploaded from, which also names the feature whose content starts using it. The
/// origin never limits where an item is used. No origin is zero, so an origin that was never set is not a valid one.
/// </summary>
public enum MediaOrigin
{
    News = 1,
    Datapads = 2,
    Messages = 3
}
