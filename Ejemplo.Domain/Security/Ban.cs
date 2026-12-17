using Ejemplo.Domain.Auth;

namespace Ejemplo.Domain.Security;

public class Ban
{
    private long id;
    public long Id { get => id; set => id = value; }

    private long userId;
    public long UserId { get => userId; set => userId = value; }

    private User? user;
    public virtual User? User { get => user; set => user = value; }

    private string reason = string.Empty;
    public string Reason { get => reason; set => reason = value; }

    private DateTime banDate;
    public DateTime BanDate { get => banDate; set => banDate = value; }

    private DateTime unbanDate;
    public DateTime UnbanDate { get => unbanDate; set => unbanDate = value; }

    private DateTime? revokedAt;
    public DateTime? RevokedAt { get => revokedAt; set => revokedAt = value; }

    public bool IsActive()
    {
        DateTime now = DateTime.UtcNow;

        return RevokedAt == null
            && BanDate <= now
            && UnbanDate > now;
    }
}