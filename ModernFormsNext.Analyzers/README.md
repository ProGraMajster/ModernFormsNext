# Optional C# layout pairing check

MFN0001 warns at a ModernFormsNext `Control.SuspendLayout()` call when a method can exit with layout still suspended. Each call increases the nesting count. A missing resume can keep later layout requests deferred even after an application has finished editing the control tree.

## Enable the analyzer

Use a C# compiler host with Roslyn 4.14 or later. From the repository root, create the local package with:

```shell
dotnet pack ModernFormsNext.Analyzers -c Release -p:PackLayoutAnalyzer=true -o artifacts/layout-feed
```

Add that directory as a local NuGet source. Reference the package in the application using the version printed by pack (the repository package version). For example:

```xml
<PackageReference Include="ModernFormsNext.Analyzers" Version="1.12.1" PrivateAssets="all" />
```

This package contains a compiler analyzer and a separate IDE code fix under `analyzers/dotnet/cs`. It adds no runtime assemblies. The framework does not install it transitively. The normal solution pack excludes this optional package.

## Correct a missing resume

In this example, returning when `skip` is true leaves one outstanding suspension.

```csharp
c.SuspendLayout();
if (skip) return;
c.Enabled = true;
c.ResumeLayout(false);
```

In a code-fix host, choose **Resume layout in a finally block**. The existing resume now runs once on either path. The original `false` releases the suspension without requesting immediate processing of deferred layout. The default argument is `true`.

```csharp
c.SuspendLayout();
try {
    if (skip) return;
    c.Enabled = true;
} finally {
    c.ResumeLayout(false);
}
```

Both snippets assume a non-null `ModernFormsNext.Control c` and a Boolean `skip` on the UI thread. Cleanup also runs if an operation in the protected block throws. Review this behavior before applying the fix. The fix requires a single direct pair, a simple conditional exit, and an omitted or literal Boolean argument. For nested batches, declarations, jumps, computed arguments or a missing resume, review the affected paths manually.

## Scope and suppression

The rule follows direct calls on the containing instance, stable parameters and directly constructed locals. It tracks nested pairs, simple Boolean conditions and direct comparisons to integer literals, explicit throws with known handlers, and cleanup through finally. A break or continue only matters if the method can subsequently exit with outstanding work. Generated code is excluded.

This is bounded intra-method analysis. It skips uncertain receiver identity, aliases, helper-mediated cleanup, captures, exception filters and unresolved exception dispatch. It intersects bounds for direct Int32 comparisons against constants on either side. A flat tuple of Boolean or Int32 constants replaces earlier facts. Uncertain deconstruction, ref and address writes are skipped. It does not infer exceptions from arbitrary calls or solve general data-dependent conditions. Complex loops and branches can exceed the analysis budget. Review such cases manually.

After opting in, the default severity is warning. Set a project or directory policy in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.MFN0001.severity = error
```

Use `none` to disable the rule for a matching file pattern. For an intentional cross-method batch, document who owns cleanup and surround the suspension with `#pragma warning disable MFN0001` and `#pragma warning restore MFN0001`.

## Verify the package

With the repository SDK, Android workload, Android SDK 36 and JDK 21 installed, run:

```powershell
dotnet build ModernFormsNext -c Release -p:EnableWindowsTargeting=true
./ModernFormsNext.Analyzers/Test-Consumers.ps1
```

The script compiles Windows and Android consumers against the framework reference assemblies. It checks the same unbalanced source without the package, with MFN0001 as an error, and with suppression, then compiles the corrected source. Logs and the private feed stay under `artifacts/layout-analyzer`.
