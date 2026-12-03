namespace Ielts.Domain.Common;

/// <summary>Base entity. All timestamps are stored in UTC.</summary>
public abstract class Entity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Entities owned by a single user. Every query must be filtered by UserId.</summary>
public interface IUserOwned
{
    Guid UserId { get; }
}

public interface ISoftDelete
{
    DateTime? DeletedAt { get; set; }
}

/// <summary>Content shipped by the app (seed) vs. created by admins later.</summary>
public interface ISeedable
{
    bool IsSeed { get; set; }
}
