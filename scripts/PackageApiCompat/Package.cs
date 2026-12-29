using System.IO.Compression;
using Microsoft.CodeAnalysis;
using NuGet.Client;
using NuGet.ContentModel;
using NuGet.Frameworks;
using NuGet.Packaging;
using NuGet.RuntimeModel;
using NuGet.Versioning;

internal sealed record Input(string File, string Version);

internal sealed class Package
{
    internal const string Core = "ModernFormsNext";
    internal const string Android = "ModernFormsNext.WindowKit.Backend.Android";
    private readonly Dictionary<string, Asset> assets = new(StringComparer.OrdinalIgnoreCase);
    private readonly ContentItemCollection content = new();
    private readonly ManagedCodeConventions conventions = new(RuntimeGraph.Empty);
    private readonly HashSet<NuGetFramework> targets = [];
    private readonly HashSet<NuGetFramework> references = [];

    internal Package(string directory, string id, Input input)
    {
        if (string.IsNullOrWhiteSpace(input.File) || !input.File.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase)
            || !NuGetVersion.TryParseStrict(input.Version, out var version))
            throw new InvalidDataException("Expected a local .nupkg and an exact semantic version.");

        using var archive = ZipFile.OpenRead(Path.Combine(directory, input.File));
        var manifest = archive.Entries.Single(e => !e.FullName.Contains('/') &&
            e.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        using var stream = manifest.Open();
        var nuspec = new NuspecReader(stream);
        if (nuspec.GetId() != id || nuspec.GetVersion().ToFullString() != version.ToFullString())
            throw new InvalidDataException($"Expected {id} {version}, found {nuspec.GetId()} {nuspec.GetVersion()}.");
        if (nuspec.GetReferenceGroups().Any())
            throw new InvalidDataException("Custom nuspec references are unsupported.");

        List<string> paths = [];
        foreach (var entry in archive.Entries)
        {
            string path = entry.FullName;
            string[] parts = path.Split('/');
            if (path.Contains('\\') || parts.Any(p => p is "." or "..") ||
                parts[0].Equals("runtimes", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unsupported asset path {path}.");

            if (entry.Name.Length == 0 || parts[0].ToLowerInvariant() is not ("lib" or "ref"))
                continue;
            if (path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase) ||
                (id == Android && entry.Name == Android + ".aar"))
                continue;
            if (parts.Length != 3 || parts[0] is not ("lib" or "ref") ||
                (entry.Name != "_._" && !path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException($"Unsupported asset {path}.");

            var framework = NuGetFramework.ParseFolder(parts[1]);
            string canonical = framework.GetShortFolderName();
            if (!framework.IsSpecificFramework || (canonical != parts[1] &&
                !(framework.HasPlatform && parts[1] == canonical + ".0")))
                throw new InvalidDataException($"Unsupported TFM {parts[1]}.");
            (parts[0] == "ref" ? references : targets).Add(framework);

            // NuGet deliberately selects empty groups over otherwise compatible fallback assets.
            paths.Add(path);
            if (entry.Name == "_._")
                continue;

            using var bytes = new MemoryStream();
            using var source = entry.Open();
            source.CopyTo(bytes);
            bytes.Position = 0;
            var symbol = Comparison.Load(entry.Name, bytes);
            if (symbol.Name + ".dll" != entry.Name || symbol.GetForwardedTypes().Any() ||
                !HasPublicType(symbol.GlobalNamespace) || (parts[0] == "lib" && symbol.GetAttributes().Any(a =>
                    a.AttributeClass?.ToDisplayString() == "System.Runtime.CompilerServices.ReferenceAssemblyAttribute")))
                throw new InvalidDataException($"Unsupported assembly, forwarder or empty public surface in {path}.");
            assets.Add(path, new(path, entry.Name, symbol));
        }
        if (!references.IsSubsetOf(targets))
            throw new InvalidDataException("A ref TFM lacks its corresponding lib assembly group.");
        content.Load(paths);
    }

    private static bool HasPublicType(INamespaceSymbol ns) =>
        ns.GetTypeMembers().Any(t => t.DeclaredAccessibility == Accessibility.Public) ||
        ns.GetNamespaceMembers().Any(HasPublicType);

    private Dictionary<string, Asset> Select(NuGetFramework target, string surface)
    {
        var criteria = conventions.Criteria.ForFramework(target);
        var patterns = conventions.Patterns;
        var selected = surface == "compile"
            ? content.FindBestItemGroup(criteria, patterns.CompileRefAssemblies, patterns.CompileLibAssemblies)
            : content.FindBestItemGroup(criteria, patterns.RuntimeAssemblies);
        if (selected == null || selected.Items.Count == 0)
            throw new InvalidDataException($"No {surface} group for {target.GetShortFolderName()}.");
        return selected.Items.Where(item => !item.Path.EndsWith("/_._", StringComparison.Ordinal))
            .Select(item => assets[item.Path]).ToDictionary(asset => asset.Name);
    }

    internal void Validate(string id)
    {
        string platform = id == Core ? "windows" : "android";
        var portable = NuGetFramework.ParseFolder("net10.0");
        if (!targets.Contains(portable))
            throw new InvalidDataException("Required net10.0 TFM missing.");
        if (!targets.Any(t => t.Platform == platform && t.Framework == portable.Framework && t.Version == portable.Version))
            throw new InvalidDataException($"Required net10.0-{platform} TFM missing.");

        foreach (var target in targets)
        foreach (string surface in new[] { "compile", "runtime" })
            if (!Select(target, surface).ContainsKey(id + ".dll"))
                throw new InvalidDataException($"Missing {surface} {id}.dll for {target.GetShortFolderName()}.");
    }

    internal void CompareTo(Package candidate, string id, Comparison report)
    {
        foreach (var target in targets.OrderBy(t => t.GetShortFolderName(), StringComparer.Ordinal))
        {
            string tfm = target.GetShortFolderName();
            // Never let nearest-framework fallback hide a removed physical package group.
            if (!candidate.targets.Contains(target))
            {
                report.Findings.Add(new(id, tfm, "runtime", id + ".dll", "MissingTFM", "", "Missing lib group."));
                continue;
            }
            if (references.Contains(target) && !candidate.references.Contains(target))
                report.Findings.Add(new(id, tfm, "compile", id + ".dll", "MissingRef", "", "Missing ref group."));

            foreach (string surface in new[] { "compile", "runtime" })
            {
                var current = candidate.Select(target, surface);
                foreach (var (name, previous) in Select(target, surface).OrderBy(a => a.Key, StringComparer.Ordinal))
                {
                    if (current.TryGetValue(name, out var next))
                        report.Compare(id, tfm, surface, previous, next);
                    else
                        report.Findings.Add(new(id, tfm, surface, name, "MissingAssembly", "", "Missing assembly."));
                }
            }
        }
    }
}
