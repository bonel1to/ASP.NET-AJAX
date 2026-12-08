using System.ComponentModel.DataAnnotations;

public sealed record Note(Guid Id, string Title, string Content, DateTime CreatedAt, bool IsPinned);

public sealed record NoteRequest(
    [property: Required, StringLength(NoteRequest.MaxTitleLength)] string? Title,
    string? Content,
    bool IsPinned = false)
{
    public const int MaxTitleLength = 100;
}
