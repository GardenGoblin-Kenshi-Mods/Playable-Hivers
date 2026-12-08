using Meitou.Data;
using Meitou.Data.Fcs;

namespace PlayableHivers.Tests.Harness;

/// <summary>
/// Disposable temporary directory for synthetic <c>.mod</c> / JSON test fixtures that always cleans up
/// on disposal (handling both <see cref="IOException"/> and <see cref="UnauthorizedAccessException"/>).
/// </summary>
internal sealed class TempDirectoryScope : IDisposable
{
    public string Path { get; }

    public TempDirectoryScope(string prefix = "ph-test")
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string WriteMod(string fileName, FcsFile file)
    {
        string modPath = System.IO.Path.Combine(Path, fileName);
        FcsWriter.WriteFile(file, modPath);
        return modPath;
    }

    public GameDatabase LoadMods(params (string FileName, FcsFile File)[] mods)
    {
        var order = new LoadOrder();
        foreach (var (fileName, file) in mods)
        {
            string modPath = WriteMod(fileName, file);
            order.Entries.Add(new LoadOrderEntry(fileName, modPath));
        }

        return GameDatabase.Load(order);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
