namespace SciFiLarpNetwork.Backend.Api.Media;

/// <summary>The response headers of an uploaded picture or media file.</summary>
internal static class StoredFileResponses
{
    /// <summary>
    /// For a file whose identifier always names the same bytes: the browser may keep it for a year, only for this person,
    /// and must not guess another type than the stored one.
    /// </summary>
    public static void MarkAsUnchangingFile(this HttpResponse response)
    {
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers.CacheControl = "private, max-age=31536000, immutable";
    }
}
