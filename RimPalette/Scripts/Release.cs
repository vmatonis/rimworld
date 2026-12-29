using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static System.IO.Path;

const string name = "RimPalette";
try
{
    string? game = Environment.GetEnvironmentVariable("RIMWORLD_HOME");
    string? managed = Environment.GetEnvironmentVariable("RIMWORLD_MANAGED");
    string? mods = Environment.GetEnvironmentVariable("RIMWORLD_MODS");
    bool deploy = false, benchmark = false;
    for (int i = 0; i < args.Length; i++)
    {
        string Value() => i + 1 < args.Length ? GetFullPath(args[++i]) : throw new ArgumentException("Missing path");
        switch (args[i])
        {
            case "--deploy": deploy = true; break;
            case "--benchmark": benchmark = true; break;
            case "--game": game = Value(); managed = null; break;
            case "--managed": managed = Value(); break;
            case "--mods": mods = Value(); break;
            case "--help":
                Console.WriteLine("build.sh [--game GAME_DIR] [--managed DLL_DIR] [--mods MODS_DIR] [--deploy] [--benchmark]");
                return 0;
            default: throw new ArgumentException($"Unknown option {args[i]}");
        }
    }

    if (managed == null)
    {
        IEnumerable<string> candidates = game == null ? SteamGames() : [game];
        managed = candidates.SelectMany(AssemblyPaths).FirstOrDefault(HasGame);
    }
    if (managed == null || !HasGame(managed))
        throw new DirectoryNotFoundException("Cannot locate RimWorld 1.7. Pass --game or --managed with the installed assembly directory.");
    managed = GetFullPath(managed);
    if (mods == null)
    {
        var dir = new DirectoryInfo(managed);
        string home = dir.Name == "MacOS" && dir.Parent?.Name == "Contents" ? dir.Parent.Parent!.FullName
            : dir.Name == "Managed" && dir.Parent?.Name == "RimWorldWin64_Data" ? dir.Parent.Parent!.FullName : dir.FullName;
        mods = Combine(home, "Mods");
        if (deploy && !Directory.Exists(mods)) throw new DirectoryNotFoundException("Supply a Mods directory with --mods.");
    }
    Console.WriteLine($"References  {managed}");
    Environment.SetEnvironmentVariable("RIMWORLD_MANAGED", managed);
    Dotnet("build", "Source/Mod", "-c", "Release", "-p:UseSharedCompilation=false", "-v:q");
    Directory.CreateDirectory("Assemblies");
    File.Copy("Source/Mod/bin/Release/net10.0/RimPalette.dll", "Assemblies/RimPalette.dll", true);
    string version = XDocument.Load("Source/Mod/RimPalette.csproj").Descendants("Version").Single().Value;
    string dist = Directory.CreateDirectory("dist").FullName;
    string package = Combine(dist, $"{name}-{version}.zip");
    string temp = Combine(dist, $".candidate-{Guid.NewGuid():N}.zip");
    try
    {
        using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        {
            foreach (var file in ReleaseFiles().Order(StringComparer.Ordinal))
            {
                var entry = zip.CreateEntry(name + "/" + file.Replace('\\', '/'), CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var input = File.OpenRead(file);
                using var output = entry.Open();
                input.CopyTo(output);
            }
        }
        Dotnet("run", "--project", "Tests", "-c", "Release", "-p:UseSharedCompilation=false", "--",
            "--managed", managed, "--package", temp);
        if (benchmark) Dotnet("run", "--project", "Benchmarks", "-c", "Release", "-p:UseSharedCompilation=false");
        File.Move(temp, package, true);
    }
    finally { File.Delete(temp); }

    Console.WriteLine($"Package     {package}");
    if (deploy)
    {
        Deploy(package, GetFullPath(mods));
        Console.WriteLine($"Restart RimWorld to load {name} {version}.");
    }
    else Console.WriteLine($"Packaged {name} {version}. To install it, run ./build.sh --deploy or .\\build.ps1 -Deploy.");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"RimPalette build failed. {ex.Message}");
    return 1;
}

static void Dotnet(params string[] options)
{
    var info = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var arg in options) info.ArgumentList.Add(arg);
    using var p = Process.Start(info)!;
    p.WaitForExit();
    if (p.ExitCode != 0) throw new InvalidOperationException($"dotnet {options[0]} exited with {p.ExitCode}");
}

static IEnumerable<string> SteamGames()
{
    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    var roots = new List<string> {
        Combine(home, "Library/Application Support/Steam"), Combine(home, ".local/share/Steam"),
        Combine(home, ".steam/steam"), Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam")
    };
    if (OperatingSystem.IsWindows())
    {
        if (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string steam)
            roots.Add(steam);
        roots.Add(Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
    }
    foreach (var root in roots.Distinct())
    {
        yield return Combine(root, "steamapps/common/RimWorld");
        string vdf = Combine(root, "steamapps/libraryfolders.vdf");
        if (!File.Exists(vdf)) continue;
        foreach (var line in File.ReadLines(vdf))
        {
            var entry = Regex.Match(line, """^\s*"path"\s+"([^"]+)"\s*$""");
            if (entry.Success) yield return Combine(entry.Groups[1].Value.Replace(@"\\", @"\"), "steamapps/common/RimWorld");
        }
    }
}

static IEnumerable<string> AssemblyPaths(string home)
{
    foreach (string relative in new[] { "RimWorld.app/Contents/MacOS", "Contents/MacOS", "", "RimWorldWin64_Data/Managed" })
        yield return Combine(home, relative);
}

static bool HasGame(string path) =>
    File.Exists(Combine(path, "Assembly-CSharp.dll")) && File.Exists(Combine(path, "UnityStubs.dll"));

static IEnumerable<string> ReleaseFiles()
{
    foreach (string file in new[] { "About/About.xml", "About/Preview.png", "Assemblies/RimPalette.dll",
                                     "LICENSE", "README.md", "CHANGELOG.md" }) yield return file;
    foreach (var (dir, mask) in new[] { ("Defs", "*.xml"), ("Languages/English/Keyed", "*.xml"),
                                         ("Textures", "*.png"), ("Docs", "*.md") })
        foreach (var file in Directory.EnumerateFiles(dir, mask, SearchOption.AllDirectories)) yield return file;
}

static void Deploy(string package, string mods)
{
    Directory.CreateDirectory(mods);
    string target = Combine(mods, name);
    if (Directory.Exists(target))
    {
        if (new DirectoryInfo(target).LinkTarget != null ||
            GetFullPath(target).Equals(GetFullPath("."), StringComparison.OrdinalIgnoreCase) ||
            Directory.Exists(Combine(target, ".git")) || Directory.Exists(Combine(target, "Source")) ||
            XDocument.Load(Combine(target, "About/About.xml")).Root?.Element("packageId")?.Value != "rimpalette.core")
            throw new IOException($"Refusing to replace an unrelated folder or link at {target}");
    }
    string stage = Combine(mods, $".RimPalette-stage-{Guid.NewGuid():N}");
    string previous = Combine(stage, "previous");
    Directory.CreateDirectory(stage);
    try
    {
        ZipFile.ExtractToDirectory(package, stage);
        if (Directory.Exists(target))
        {
            // RimWorld stores the local Workshop association outside the release archive.
            string workshopId = Combine("About", "PublishedFileId.txt");
            if (File.Exists(Combine(target, workshopId)))
                File.Copy(Combine(target, workshopId), Combine(stage, name, workshopId));
            Directory.Move(target, previous);
        }
        try { Directory.Move(Combine(stage, name), target); }
        catch
        {
            if (Directory.Exists(previous)) Directory.Move(previous, target);
            throw;
        }
        Console.WriteLine($"Installed   {target}");
        if (Directory.Exists(previous)) Directory.Delete(previous, true);
    }
    finally
    {
        // A failed rollback must never delete the last good installation.
        if (Directory.Exists(previous)) Console.Error.WriteLine($"Retained original installation at {previous}");
        else if (Directory.Exists(stage)) Directory.Delete(stage, true);
    }
}
