using System.IO.Compression;
using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;
using Verse;

var managed = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    .Single(a => a.Key == "Managed").Value!;
AssemblyLoadContext.Default.Resolving += (loader, name) =>
{
    var path = Path.GetFullPath(Path.Combine(managed, name.Name + ".dll"));
    return File.Exists(path) ? loader.LoadFromAssemblyPath(path) : null;
};
Directory.SetCurrentDirectory(Path.GetFullPath("../../../..", AppContext.BaseDirectory));
var game = new DirectoryInfo(managed);
TestAndPackage(game.Name == "MacOS" ? game.Parent!.Parent!.FullName : game.FullName);

static void TestAndPackage(string game)
{
    DeepProfiler.enabled = false; // No player preferences in the standalone test process.
    var defs = new XmlDocument();
    defs.LoadXml("<Defs/>");
    var core = Path.Combine(game, "Data/Core/Defs/Misc/SongDefs");
    foreach (var file in Directory.GetFiles(core, "*.xml").Append("Defs/Hearthlight.xml"))
    {
        var xml = new XmlDocument();
        xml.Load(file);
        foreach (XmlNode node in xml.SelectNodes("/Defs/SongDef")!)
            defs.DocumentElement!.AppendChild(defs.ImportNode(node, true));
    }

    var about = XElement.Load("About/About.xml");
    Require(about.Name == "ModMetaData" && (string?)about.Element("name") == "Hearthlight" &&
            (string?)about.Element("packageId") == "vmatonis.hearthlight" &&
            (string?)about.Element("supportedVersions")?.Element("li") == "1.7", "Mod metadata");
    var version = Version.Parse(about.Element("modVersion")!.Value);

    // Use RimWorld's own XML reader and patch operations, without starting a game.
    var patch = new XmlDocument();
    patch.Load("Patches/Soundtrack.xml");
    var operations = patch.SelectNodes("/Patch/Operation")!.Cast<XmlNode>()
        .Select(node => DirectXmlToObject.ObjectFromXml<PatchOperation>(node, doPostLoad: false)).ToList();
    foreach (var op in operations)
    {
        Require(op.Apply(defs), $"Patch failed: {op}");
    }

    var songs = defs.SelectNodes("/Defs/SongDef")!.Cast<XmlNode>()
        .Select(node => DirectXmlToObject.ObjectFromXml<SongDef>(node, doPostLoad: true)).ToList();
    Require(songs.Select(s => s.defName).Distinct().Count() == songs.Count, "Song IDs must be unique");
    var playable = songs.Where(s => s.playOnMap).ToList();
    Require(playable.Count == 10 && playable.All(s => s.defName.StartsWith("Hearthlight_") &&
        s.clipPath == "Hearthlight/" + s.defName["Hearthlight_".Length..] && s.commonality > 0 &&
        s.volume > 0 && s.allowedSeasons == null && s.minRoyalTitle == null), "Map rotation");
    Require(playable.Count(s => s.tense && s.allowedTimeOfDay == TimeOfDay.Any) == 2, "Danger rotation");
    foreach (var time in new[] { TimeOfDay.Day, TimeOfDay.Night })
    {
        var peaceful = playable.Where(s => !s.tense).ToList();
        Require(peaceful.Count(s => s.allowedTimeOfDay == time) == 2 &&
                peaceful.Count(s => s.allowedTimeOfDay == TimeOfDay.Any) == 4, $"{time} rotation");
    }
    Require(songs.Single(s => s.defName == "EntrySong").clipPath == "Hearthlight/ALightInTheWindow", "Menu");
    Require(songs.Single(s => s.defName == "EndCreditsSong").clipPath == "Hearthlight/AllTheWayHome", "Credits");
    Console.WriteLine($"Checked {songs.Count} song definitions, 6 daytime, 6 nighttime and 2 danger choices, menu and credits.");

    // Exercise the optional named sequence branches even on Core-only installations.
    var sequences = new XmlDocument();
    sequences.LoadXml("""
        <Defs>
          <SongDef><defName>CalmEvent</defName><clipPath>Songs/Event/Calm</clipPath><playOnMap>true</playOnMap></SongDef>
          <SongDef><defName>DangerEvent</defName><clipPath>Songs/Event/Danger</clipPath><tense>true</tense></SongDef>
          <SongDef><defName>OdysseyCreditsSong</defName><clipPath>Songs/Event/Ending</clipPath></SongDef>
          <SongDef><defName>OtherMusic</defName><clipPath>OtherMod/Tune</clipPath></SongDef>
        </Defs>
        """);
    foreach (var op in operations) op.Apply(sequences);
    foreach (var (id, path) in new[] {
        ("CalmEvent", "Hearthlight/GlowcapGrotto"),
        ("DangerEvent", "Hearthlight/VioletPatrol"),
        ("OdysseyCreditsSong", "Hearthlight/AllTheWayHome"),
        ("OtherMusic", "OtherMod/Tune")
    })
    {
        var node = sequences.SelectSingleNode($"/Defs/SongDef[defName='{id}']")!;
        Require(node["clipPath"]!.InnerText == path, id);
        if (id == "OtherMusic") Require(node["playOnMap"] == null, id);
        else Require(node["playOnMap"]!.InnerText == "false" && playable.Any(s => s.clipPath == path), id);
    }
    Console.WriteLine("Checked 4 synthetic sequence and compatibility cases.");

    var files = playable.Select(s => $"Sounds/{s.clipPath}.ogg").ToList();
    var hashes = new HashSet<string>();
    foreach (var file in files)
    {
        var bytes = File.ReadAllBytes(file);
        Require(bytes.AsSpan().StartsWith("OggS"u8) && bytes.AsSpan(0, 64).IndexOf("vorbis"u8) >= 0,
            $"Expected Ogg Vorbis in {file}");
        Require(hashes.Add(Convert.ToHexString(SHA256.HashData(bytes))), $"Repeated track in {file}");
    }
    files.AddRange(["About/About.xml", "Defs/Hearthlight.xml", "Patches/Soundtrack.xml", "README.md"]);
    Directory.CreateDirectory("dist");
    var target = $"dist/Hearthlight-{version}.zip";
    using (var stream = File.Create(target + ".tmp"))
    using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
    {
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var entry = zip.CreateEntry($"Hearthlight/{file}", CompressionLevel.NoCompression);
            entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var input = File.OpenRead(file);
            using var output = entry.Open();
            input.CopyTo(output);
        }
    }
    File.Move(target + ".tmp", target, overwrite: true);
    Console.WriteLine($"Checked 10 unique Vorbis files and packaged {target}.");
}

static void Require(bool valid, string message)
{
    if (!valid) throw new InvalidDataException(message);
}
