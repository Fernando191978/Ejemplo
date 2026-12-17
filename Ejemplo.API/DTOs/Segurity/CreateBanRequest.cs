namespace Ejemplo.API.DTOs.Security;

public class CreateBanRequest
{
    public long UserId { get; set; }

    public string Reason { get; set; } = string.Empty;

    public DateTime BanDate { get; set; }

    public DateTime UnbanDate { get; set; }
}