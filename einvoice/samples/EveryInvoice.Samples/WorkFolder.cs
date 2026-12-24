namespace EveryInvoice.Samples;

/// <summary>An empty current folder for one test, so that samples can use short file names.</summary>
internal sealed class WorkFolder : IDisposable
{
    private static readonly string Start = AppContext.BaseDirectory;

    public WorkFolder()
    {
        Path = Directory.CreateTempSubdirectory("everyinvoice-samples-").FullName;
        Directory.SetCurrentDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        Directory.SetCurrentDirectory(Start);
        Directory.Delete(Path, true);
    }
}
