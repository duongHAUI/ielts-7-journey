namespace Ielts.Application.Common;

/// <summary>Object storage abstraction (local disk in development, S3-compatible in production).</summary>
public interface IFileStorage
{
    Task<string> SaveAsync(string key, Stream content, string contentType, CancellationToken ct);
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);
    Task DeleteAsync(string key, CancellationToken ct);
    Task DeletePrefixAsync(string prefix, CancellationToken ct);
}

public interface IUserDataEraser
{
    Task EraseFilesAsync(Guid userId);
}

public static class StorageKeys
{
    public static string UserPrefix(Guid userId) => $"users/{userId:N}/";
    public static string SpeakingAudio(Guid userId, Guid sessionId, Guid turnId, string ext) =>
        $"{UserPrefix(userId)}speaking/{sessionId:N}/{turnId:N}.{ext}";
}
