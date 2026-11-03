namespace WtkApp.Services.TeilnehmerImport;

public interface ITeilnehmerDateiParser
{
    string FileExtension { get; }

    Task<IReadOnlyList<string[]>> ParseAsync(Stream stream, CancellationToken cancellationToken = default);
}
