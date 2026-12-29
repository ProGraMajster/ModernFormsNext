using Microsoft.CodeAnalysis;
using Microsoft.DotNet.ApiCompatibility;
using Microsoft.DotNet.ApiCompatibility.Logging;
using Microsoft.DotNet.ApiCompatibility.Rules;
using Microsoft.DotNet.ApiSymbolExtensions;
using Microsoft.DotNet.ApiSymbolExtensions.Logging;

internal sealed record Finding(string Package, string Tfm, string Surface, string Assembly,
    string Rule, string Member, string Message, string? Reason = null);

internal sealed record ExceptionKey(string Package, string Tfm, string Surface, string Assembly,
    string Rule, string Member, string Reason);

internal sealed record Check(string Package, string Tfm, string Surface, string Assembly,
    string BaselineAsset, string CandidateAsset);

internal sealed class Comparison(List<ExceptionKey> exceptions)
{
    internal List<Check> Checks { get; } = [];
    internal List<Finding> Findings { get; } = [];

    internal void Compare(string id, string tfm, string surface, Asset left, Asset right)
    {
        // Each side must have its own symbol context, even with identical assembly identities.
        var comparer = new ApiComparerFactory(new RuleFactory(new Diagnostics())).Create();
        foreach (var difference in comparer.GetDifferences(left.Symbol, right.Symbol))
        {
            string rule = difference.DiagnosticId;
            string member = difference.ReferenceId ?? "";
            var waiver = exceptions.SingleOrDefault(e => e.Package == id && e.Tfm == tfm &&
                e.Surface == surface && e.Assembly == left.Name && e.Rule == rule && e.Member == member);
            if (waiver != null && rule.StartsWith("CP", StringComparison.Ordinal) && member.Length > 0)
                exceptions.Remove(waiver);
            else
                waiver = null;

            Findings.Add(new(id, tfm, surface, left.Name, rule, member, difference.Message, waiver?.Reason));
        }
        Checks.Add(new(id, tfm, surface, left.Name, left.Path, right.Path));
    }

    internal static IAssemblySymbol Load(string name, Stream stream)
    {
        var loader = new AssemblySymbolLoaderFactory(new Diagnostics()).Create(shouldResolveReferences: false);
        return loader.LoadAssembly(name, stream) ?? throw new InvalidDataException($"Cannot load {name}.");
    }

    // ApiCompat differences are returned as data. Other diagnostics indicate a partial comparison.
    private sealed class Diagnostics : ISuppressibleLog
    {
        public bool HasLoggedErrors => false;
        public bool HasLoggedErrorSuppressions => false;
        public void LogMessage(string message) { }
        public void LogMessage(MessageImportance importance, string message) { }
        public void LogError(string message) => throw new InvalidDataException(message);
        public void LogError(string code, string message) => throw new InvalidDataException($"{code} {message}");
        public void LogWarning(string message) => LogError(message);
        public void LogWarning(string code, string message) => LogError(code, message);
        public bool LogError(Suppression suppression, string code, string message) =>
            throw new InvalidDataException($"{code} {message}");
        public bool LogWarning(Suppression suppression, string code, string message) =>
            LogError(suppression, code, message);
    }
}

internal sealed record Asset(string Path, string Name, IAssemblySymbol Symbol);
