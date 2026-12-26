namespace Horizonte.Api.Domain;

// Global: shared by every user and managed only by admins.
public class Category
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public CategoryType Type { get; set; }
}
