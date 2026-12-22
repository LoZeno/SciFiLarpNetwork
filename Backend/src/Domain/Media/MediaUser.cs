namespace SciFiLarpNetwork.Backend.Domain.Media;

/// <summary>
/// The feature whose content uses a media item. It is a list of its own, apart from <see cref="MediaOrigin"/>: personal
/// files place media and never upload it. Members share their name with the origin of the same feature, because stored
/// events keep the name.
/// </summary>
public enum MediaUser
{
    News = 1,
    Datapads = 2,
    Messages = 3,
    PersonalFiles = 4
}
