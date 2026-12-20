using SciFiLarpNetwork.Common.ContentMarkdown;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;

namespace SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;

/// <summary>
/// A contact's notes as plain text. It is kept with the contact because parsing some notes is slow, and a list shows up to
/// 200 of them. A change to what <see cref="ContentMarkdown.Parse"/> reads as text leaves this text as it was until the
/// contact list projection is rebuilt.
/// </summary>
/// <param name="FirstLine">The first line that has text; empty when there is none.</param>
public sealed record StoredNotesText(string Text, string FirstLine)
{
    public static StoredNotesText Empty { get; } = new(string.Empty, string.Empty);

    /// <param name="notes">Notes in Markdown, which hold no pictures.</param>
    public static StoredNotesText From(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return Empty;
        }

        ContentTextBlock[] blocks = [.. new ContentBlockBuilder(_ => null).Build(notes).OfType<ContentTextBlock>()];
        return new StoredNotesText(
            string.Join('\n', blocks.Select(block => block.PlainText)),
            blocks.SelectMany(block => string.Concat(block.Inlines.Select(run => run.IsLineBreak ? "\n" : run.Text)).Split('\n'))
                .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line)) ?? string.Empty);
    }
}
