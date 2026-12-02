namespace Thor.App.Services;

public interface IDocumentSaver
{
    Task<bool> SaveAsync(CancellationToken ct = default);
}
