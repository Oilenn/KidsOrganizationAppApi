namespace KidsOrganizationApp.Domain;

public sealed class DocumentContent
{
    public Guid DocumentId { get; init; }
    public required byte[] Data { get; init; }
    public required string ContentType { get; init; }
}
