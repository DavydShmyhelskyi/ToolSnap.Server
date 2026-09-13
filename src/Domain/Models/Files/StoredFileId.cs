namespace Domain.Models.Files
{
    public record StoredFileId(Guid Value)
    {
        public static StoredFileId Empty() => new(Guid.Empty);
        public static StoredFileId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
