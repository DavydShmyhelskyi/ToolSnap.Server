namespace Domain.Models.ToolInfo
{
    public record ToolSubtypeId(Guid Value)
    {
        public static ToolSubtypeId Empty() => new(Guid.Empty);
        public static ToolSubtypeId New() => new(Guid.NewGuid());
        public override string ToString() => Value.ToString();
    }
}
