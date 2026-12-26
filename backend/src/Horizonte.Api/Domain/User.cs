namespace Horizonte.Api.Domain;

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;

    // Money the user has today. The forecast starts from here.
    public decimal CurrentBalance { get; set; }
}
