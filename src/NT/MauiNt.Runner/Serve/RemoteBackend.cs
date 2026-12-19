using System.Diagnostics;

namespace MauiNt.Runner.Serve;

/// <summary>
/// The remote backend of a MAUI NT application (docs/REMOTE.md): MauiNt.Platform.Remote.dll, which MAUI NT's host
/// references, so every application built on MAUI NT ships it. An application is started with it by
/// <c>MAUINT_PLATFORM=remote</c> (and MAUI NT's <c>MAUINT_PLATFORM</c>, which the platform layer reads).
/// </summary>
internal static class RemoteBackend
{
    /// <summary>The short name of the backend.</summary>
    internal const string Platform = "remote";

    internal const string FileName = "MauiNt.Platform.Remote.dll";

    /// <summary>Whether an application has the backend: the DLL next to it, or its deps.json lists it.</summary>
    internal static bool ShippedWith(string assembly)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(assembly))!;
        if (File.Exists(Path.Combine(folder, FileName)))
        {
            return true;
        }

        string deps = Path.ChangeExtension(assembly, ".deps.json");
        try
        {
            return File.Exists(deps) && File.ReadAllText(deps).Contains("MauiNt.Platform.Remote", StringComparison.Ordinal);
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>Null when an application can get the backend, else why not.</summary>
    internal static string? Missing(string assembly) => ShippedWith(assembly)
        ? null
        : $"'{Path.GetFileName(assembly)}' has no {FileName}: build it on a MAUI NT that has the remote backend (MauiNt references it).";

    /// <summary>The start of an application with the remote backend.</summary>
    internal static void Prepare(ProcessStartInfo start, string assembly)
    {
        start.Environment["MAUINT_PLATFORM"] = Platform;
        start.Environment["MAUINT_PLATFORM"] = Platform;
    }
}
