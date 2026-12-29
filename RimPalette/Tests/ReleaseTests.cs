using System.IO.Compression;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace RimPalette.Tests;

internal static partial class Program
{
    const string AssemblyPath = "Assemblies/RimPalette.dll";

    static void ReleaseTests(string? package, string? managed)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Tests", "Tests.csproj"))) root = root.Parent;
        if (root == null) throw new DirectoryNotFoundException("Cannot locate RimPalette repository");
        string At(string path) => Path.Combine(root.FullName, path);
        Test("About metadata", () =>
        {
            var xml = XElement.Load(At("About/About.xml"));
            Check(xml.Name == "ModMetaData" && (string?)xml.Element("packageId") == "rimpalette.core" &&
                (string?)xml.Element("author") == "RimPalette Contributors", "Unexpected author, package or XML root");
            Check(xml.Element("supportedVersions")?.Elements("li").Any(e => e.Value == "1.7") == true, "Missing 1.7 support");
            var version = XDocument.Load(At("Source/Mod/RimPalette.csproj")).Descendants("Version").Single().Value;
            Check((string?)xml.Element("modVersion") == version, "Project and About versions differ");
            if (package != null)
                Check(AssemblyName.GetAssemblyName(At(AssemblyPath)).Version?.ToString(3) == version,
                    "Packaged assembly version mismatch");
        });
        Test("keybinding XML", () =>
        {
            var defs = LoadElements(At("Defs"), "Defs");
            var bindings = defs.Where(e => e.Name == "KeyBindingDef").ToArray();
            string? category = (string?)defs.Single(e => e.Name == "KeyBindingCategoryDef").Element("defName");
            Check(!string.IsNullOrEmpty(category) && bindings.Length == 3 &&
                bindings.All(b => (string?)b.Element("category") == category), "Expected three bindings under a dedicated category");
            Check((string?)defs.Single(e => e.Name == "KeyBindingCategoryDef").Element("isGameUniversal") != "true",
                "Single-key Architect bindings would conflict with the chord");
            var names = bindings.Select(b => (string?)b.Element("defName")).ToArray();
            Check(names.All(n => !string.IsNullOrWhiteSpace(n) && n != "Misc12") && names.Distinct().Count() == 3,
                "Missing, duplicate or vanilla binding name");
            Check(bindings.Count(b => (string?)b.Element("defaultKeyCodeA") == "P") == 1, "Expected P trigger");
            Check(bindings.Any(b => (string?)b.Element("defaultKeyCodeA") == "LeftShift" &&
                (string?)b.Element("defaultKeyCodeB") == "RightShift"), "Expected both Shift keys");
        });
        Test("English keyed XML", () =>
        {
            var entries = LoadElements(At("Languages/English/Keyed"), "LanguageData");
            Check(entries.Length > 0 && entries.All(e => !string.IsNullOrWhiteSpace(e.Value)), "Missing translations");
            Check(entries.Select(e => e.Name).Distinct().Count() == entries.Length, "Duplicate translation key");
        });

        if (package != null) Test("package whitelist and contents", () => VerifyPackage(root.FullName, package));
        if (managed != null) Test("public API and game assembly resolution", () => VerifyReferences(At(AssemblyPath), managed));
        if (managed != null) Test("load installed dependencies", () => AssemblyTests(root.FullName, managed));
        if (managed == null || package == null)
            Console.WriteLine("Release checks require --managed DIR for references and --package ZIP for archive contents.");
    }

    static XElement[] LoadElements(string directory, string root)
    {
        return Directory.GetFiles(directory, "*.xml", SearchOption.AllDirectories).SelectMany(path =>
        {
            var xml = XElement.Load(path);
            Check(xml.Name == root, $"Invalid XML root in {path}");
            return xml.Elements();
        }).ToArray();
    }

    static void VerifyPackage(string root, string path)
    {
        const string prefix = "RimPalette/";
        using var zip = ZipFile.OpenRead(path);
        var files = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in zip.Entries)
        {
            string name = entry.FullName;
            Check(name.StartsWith(prefix, StringComparison.Ordinal) && !name.Contains('\\') && !name.Contains(':') &&
                name.TrimEnd('/').Split('/').All(part => part.Length > 0 && part[0] != '.'), $"Bad path {name}");
            if (name.EndsWith('/')) continue;
            name = name[prefix.Length..];
            Check(names.Add(name), $"Duplicate entry {name}");
            files.Add(name);
            bool allowed = name is "About/About.xml" or "About/Preview.png" or AssemblyPath or "LICENSE" or "README.md" or "CHANGELOG.md"
                || (name.StartsWith("Defs/") || name.StartsWith("Languages/English/Keyed/")) && name.EndsWith(".xml")
                || name.StartsWith("Textures/") && name.EndsWith(".png")
                || name.StartsWith("Docs/") && name.EndsWith(".md");
            Check(allowed && entry.Length > 0, $"Unexpected or empty file {name}");
            byte[] local = File.ReadAllBytes(Path.Combine(root, name));
            using var stream = entry.Open();
            Check(entry.Length == local.Length && StreamMatches(stream, local), $"Stale or corrupt package entry {name}");
            if (name.EndsWith(".png"))
                Check(local.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }), $"Invalid PNG {name}");
        }
        foreach (var file in new[] { "About/About.xml", "About/Preview.png", AssemblyPath, "LICENSE" })
            Check(files.Contains(file), $"Missing {file}");
        foreach (var (directory, pattern) in new[] { ("Defs", "*.xml"), ("Languages/English/Keyed", "*.xml"), ("Textures", "*.png") })
        {
            if (directory == "Textures" && !Directory.Exists(Path.Combine(root, directory))) continue;
            foreach (var file in Directory.GetFiles(Path.Combine(root, directory), pattern, SearchOption.AllDirectories))
                Check(files.Contains(Path.GetRelativePath(root, file).Replace('\\', '/')), $"Missing {file}");
        }
    }

    static bool StreamMatches(Stream stream, byte[] expected)
    {
        byte[] actual = new byte[expected.Length];
        stream.ReadExactly(actual);
        return expected.AsSpan().SequenceEqual(actual) && stream.ReadByte() == -1;
    }

    // Read ECMA-335 metadata directly. Never load or execute the game inside the test runner.
    static void VerifyReferences(string assembly, string managed)
    {
        using var stream = File.OpenRead(assembly);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        Check(metadata.GetString(metadata.GetAssemblyDefinition().Name) == "RimPalette", "Wrong assembly name");
        var publicApi = metadata.TypeDefinitions.Select(h => metadata.GetTypeDefinition(h))
            .Where(t => (t.Attributes & TypeAttributes.Public) != 0 && metadata.GetString(t.Namespace) == "RimPalette.API")
            .ToDictionary(t => metadata.GetString(t.Name));
        foreach (string name in new[] { "ICommandProvider", "PaletteCommand", "CommandContext", "RimPaletteAPI" })
            Check(publicApi.ContainsKey(name), $"Missing public RimPalette.API.{name}");
        var api = publicApi["RimPaletteAPI"];
        var version = api.GetFields().Select(h => metadata.GetFieldDefinition(h))
            .Single(f => metadata.GetString(f.Name) == "Version");
        Check((version.Attributes & FieldAttributes.FieldAccessMask) == FieldAttributes.Public &&
            metadata.GetBlobReader(metadata.GetConstant(version.GetDefaultValue()).Value).ReadInt32() == 1,
            "Expected public API version 1");
        var methods = api.GetMethods().Select(h => metadata.GetMethodDefinition(h))
            .Where(m => (m.Attributes & MethodAttributes.MemberAccessMask) == MethodAttributes.Public)
            .Select(m => metadata.GetString(m.Name)).ToHashSet();
        foreach (string name in new[] { "RegisterCommand", "RegisterProvider", "Remove" })
            Check(methods.Contains(name), $"Missing public API method {name}");
        var references = metadata.AssemblyReferences.Select(h => metadata.GetAssemblyReference(h).GetAssemblyName()).ToArray();
        foreach (string name in new[] { "Assembly-CSharp", "UnityStubs" })
            Check(references.Any(r => r.Name == name), $"Missing mod reference to {name}");
        foreach (var reference in references)
        {
            Check(reference.Name != "RimPalette.Search", "Search library must be compiled into RimPalette");
            string source = Path.Combine(managed, $"{reference.Name}.dll");
            var installed = AssemblyName.GetAssemblyName(source);
            Check(installed.Name == reference.Name && installed.Version >= reference.Version &&
                (installed.GetPublicKeyToken() ?? []).SequenceEqual(reference.GetPublicKeyToken() ?? []),
                $"Expected {reference}, found {installed} in {source}");
        }
        Console.WriteLine($"Resolved {references.Length} references against the installed game.");
    }
}
