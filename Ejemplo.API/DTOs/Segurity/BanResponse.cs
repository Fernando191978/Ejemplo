namespace Ejemplo.API.DTOs.Security;

public class BanResponse
{
    public long Id { get; set; }

    public long UserId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DateTime BanDate { get; set; }

    public DateTime UnbanDate { get; set; }

    public DateTime? RevokedAt { get; set; }

    public bool IsActive { get; set; }
}