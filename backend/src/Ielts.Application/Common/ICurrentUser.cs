namespace Ielts.Application.Common;

public interface ICurrentUser
{
    /// <summary>Authenticated user id. Throws if the request is anonymous.</summary>
    Guid Id { get; }
    bool IsAuthenticated { get; }
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public record PageQuery(int Page = 1, int PageSize = 20)
{
    public int SafePage => Math.Max(1, Page);
    public int SafeSize => Math.Clamp(PageSize, 1, 100);
    public int Skip => (SafePage - 1) * SafeSize;
}
