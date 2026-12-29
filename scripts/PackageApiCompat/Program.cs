using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed record Plan(List<Selection> Packages, List<ExceptionKey> Exceptions);
internal sealed record Selection(string Id, Input Candidate, Input? Baseline, bool FirstRelease = false);
internal sealed record Result(string Package, string? Baseline, string Candidate, string Status, string? Error);
internal sealed record Report(string Status, int ExitCode, string SdkVersion, List<Result> Packages, List<Check> Checks,
    List<Finding> Findings, List<ExceptionKey> UnusedExceptions, string? Error);

internal static class Program
{
    private static readonly string Sdk = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "ApiCompatSdk").Value!;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private static int Main(string[] args)
    {
        if (args.Length != 2 || !args[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine("Usage: PackageApiCompat plan.json separate-report.json");
            return 3;
        }

        var report = Run(Path.GetFullPath(args[0]));
        Console.WriteLine($"Package API comparison: {report.Status} ({report.Checks.Count} checks, SDK {report.SdkVersion})");
        if (report.Error != null)
            Console.WriteLine(report.Error);
        foreach (var result in report.Packages)
            Console.WriteLine($"{result.Package} {result.Baseline} -> {result.Candidate}: {result.Status} {result.Error}");
        foreach (var f in report.Findings)
            Console.WriteLine($"{f.Package} {f.Tfm} {f.Surface} {f.Assembly} {f.Rule} {f.Member} {f.Message} {f.Reason}");
        foreach (var unused in report.UnusedExceptions)
            Console.WriteLine($"Unused exception: {unused}");
        try
        {
            string temp = args[1] + "." + Guid.NewGuid() + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(report, Json));
            File.Move(temp, args[1], overwrite: true);
            return report.ExitCode;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Cannot write report: {e.Message}");
            return 3;
        }
    }

    private static Report Run(string path)
    {
        List<Result> results = [];
        List<ExceptionKey> unused = [];
        Comparison comparison = new(unused);
        Report Finish(string status, int code, string? error = null) =>
            new(status, code, Sdk, results, comparison.Checks, comparison.Findings, unused, error);

        try
        {
            var plan = JsonSerializer.Deserialize<Plan>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException("Missing plan.");
            if (!plan.Packages.Select(p => p.Id).Order(StringComparer.Ordinal).SequenceEqual([Package.Core, Package.Android]))
                throw new InvalidDataException($"Supply exactly {Package.Core} and {Package.Android}.");
            if (plan.Exceptions.Any(e => string.IsNullOrWhiteSpace(e.Reason) || string.IsNullOrWhiteSpace(e.Member)))
                throw new InvalidDataException("Every exception requires a member and reason.");
            unused.AddRange(plan.Exceptions);

            foreach (var selection in plan.Packages)
            {
                string id = selection.Id;
                string directory = Path.GetDirectoryName(path)!;
                string status;
                string? error = null;
                string stage = "candidate";
                try
                {
                    var candidate = new Package(directory, id, selection.Candidate);
                    if (selection.FirstRelease)
                    {
                        if (selection.Baseline != null)
                            throw new InvalidDataException("First release must have a null baseline.");
                        candidate.Validate(id);
                        status = "firstRelease";
                    }
                    else
                    {
                        stage = "baseline";
                        var baseline = new Package(directory, id, selection.Baseline ??
                            throw new InvalidDataException("Missing baseline."));
                        baseline.Validate(id);
                        stage = "comparison";
                        baseline.CompareTo(candidate, id, comparison);
                        status = comparison.Findings.Any(f => f.Package == id && f.Reason == null)
                            ? "breaking" : "compatible";
                        if (status == "compatible")
                            candidate.Validate(id);
                    }
                }
                catch (Exception e)
                {
                    status = "incomplete";
                    error = $"{stage}: {e.Message}";
                }
                results.Add(new(id, selection.Baseline?.Version, selection.Candidate.Version, status, error));
            }

            if (unused.Count != 0 || results.Any(r => r.Status == "incomplete"))
                return Finish("incomplete", 3);
            if (results.Any(r => r.Status == "breaking"))
                return Finish("breaking", 2);
            if (results.Any(r => r.Status == "firstRelease"))
                return Finish("firstRelease", 4);
            return Finish("compatible", 0);
        }
        catch (Exception e)
        {
            return Finish("incomplete", 3, e.Message);
        }
    }
}
