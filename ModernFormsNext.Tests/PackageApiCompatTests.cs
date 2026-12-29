using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace ModernFormsNext.Tests;

public sealed class PackageApiCompatTests(PackageApiCompatTests.Fixtures fixtures)
    : IClassFixture<PackageApiCompatTests.Fixtures>
{
    private const string Core = "ModernFormsNext";
    private const string Android = "ModernFormsNext.WindowKit.Backend.Android";
    private const string Portable = "net10.0";
    private const string Windows = "net10.0-windows7.0";
    private const string Native = "net10.0-android36.0";
    private const string Original = "public void Open(int value) {} protected void Close() {}";
    private const string Removal = "protected void Close() {}";

    [Theory]
    [InlineData(Core, Windows, Removal, "M:Widget.Open(System.Int32)")]
    [InlineData(Android, Native, "public void Open(int value) {}", "M:Widget.Close")]
    [InlineData(Android, Portable, "public void Open(string value) {} protected void Close() {}", "M:Widget.Open(System.Int32)")]
    public async Task BreakIsReportedOnlyForAffectedTarget(string id, string tfm, string change, string member)
    {
        var plan = await fixtures.Plan(id, files => files[$"lib/{tfm}/{id}.dll"] = change);
        var result = await fixtures.Run(plan, 2);
        Assert.Equal(2, result["findings"]!.AsArray().Count);
        Assert.All(result["findings"]!.AsArray(), f =>
        {
            Assert.Equal(id, f!["package"]!.ToString());
            Assert.Equal(tfm, f["tfm"]!.ToString());
            Assert.Equal(id + ".dll", f["assembly"]!.ToString());
            Assert.Equal("CP0002", f["rule"]!.ToString());
            Assert.Equal(member, f["member"]!.ToString());
        });
    }

    [Fact]
    public async Task AdditionsAndNewTfmPassButReplacementFails()
    {
        var plan = await fixtures.Plan(Core, files =>
        {
            files[$"lib/{Portable}/{Core}.dll"] = Original + " public void Extra() {}";
            files[$"lib/net10.0-windows10.0.19041.0/{Core}.dll"] = Original;
        });
        var result = await fixtures.Run(plan, 0);
        Assert.Equal(8, result["checks"]!.AsArray().Count);
        Assert.Empty(result["findings"]!.AsArray());

        plan = await fixtures.Plan(Core, files =>
        {
            files.Remove($"lib/{Windows}/{Core}.dll");
            files[$"lib/net10.0-windows10.0.19041.0/{Core}.dll"] = Original;
        });
        var lost = Assert.Single((await fixtures.Run(plan, 2))["findings"]!.AsArray());
        Assert.Equal("MissingTFM", lost!["rule"]!.ToString());
        Assert.Equal(Windows, lost["tfm"]!.ToString());
    }

    [Theory]
    [InlineData("ref", "compile")]
    [InlineData("lib", "runtime")]
    public async Task RefAndLibAreComparedIndependently(string folder, string surface)
    {
        var plan = await fixtures.Plan(Core, files => files[$"{folder}/{Windows}/{Core}.dll"] = Removal,
            files => files[$"ref/{Windows}/{Core}.dll"] = Original);
        var finding = Assert.Single((await fixtures.Run(plan, 2))["findings"]!.AsArray());
        Assert.Equal(surface, finding!["surface"]!.ToString());
    }

    [Fact]
    public async Task PortableRefTakesPrecedenceOverPlatformLib()
    {
        var plan = await fixtures.Plan(Core, files => files[$"ref/{Portable}/{Core}.dll"] = Removal);
        var result = await fixtures.Run(plan, 2);
        var checks = result["checks"]!.AsArray();
        Assert.Contains(checks, c => c!["tfm"]!.ToString() == Windows &&
            c["baselineAsset"]!.ToString() == $"lib/{Windows}/{Core}.dll" &&
            c["candidateAsset"]!.ToString() == $"ref/{Portable}/{Core}.dll");
        Assert.Equal(new[] { Portable, Windows }, result["findings"]!.AsArray().Select(f => f!["tfm"]!.ToString()));
        Assert.All(result["findings"]!.AsArray(), f => Assert.Equal("compile", f!["surface"]!.ToString()));
    }

    [Fact]
    public async Task RemovingRefGroupCannotBeHiddenByAnIdenticalLib()
    {
        string path = $"ref/{Windows}/{Core}.dll";
        var plan = await fixtures.Plan(Core, files => files.Remove(path), files => files[path] = Original);
        var lost = Assert.Single((await fixtures.Run(plan, 2))["findings"]!.AsArray());
        Assert.Equal("MissingRef", lost!["rule"]!.ToString());
    }

    [Fact]
    public async Task EmptyRefGroupMatchesCleanConsumerRestore()
    {
        var plan = await fixtures.Plan(Core, files => files["ref/net10.0/_._"] = "",
            files => files["lib/net10.0/Fixture.dll"] = Original);
        var package = plan["packages"]![0]!;
        var baseline = await fixtures.Restore(package["baseline"]!);
        var candidate = await fixtures.Restore(package["candidate"]!);
        const string dll = "lib/net10.0/Fixture.dll";
        Assert.NotNull(baseline["compile"]![dll]);
        Assert.NotNull(candidate["compile"]!["ref/net10.0/_._"]);
        Assert.Null(candidate["compile"]![dll]);
        Assert.NotNull(candidate["runtime"]![dll]);

        var result = await fixtures.Run(plan, 2);
        Assert.Contains(result["findings"]!.AsArray(), f => f!["assembly"]!.ToString() == "Fixture.dll" &&
            f["surface"]!.ToString() == "compile" && f["rule"]!.ToString() == "MissingAssembly");
        Assert.Contains(result["checks"]!.AsArray(), c => c!["candidateAsset"]!.ToString() == dll &&
            c["surface"]!.ToString() == "runtime");
    }

    [Fact]
    public async Task ExceptionsRequireExactScopeReasonAndCurrentFinding()
    {
        var plan = await fixtures.Plan(Core, files => files[$"ref/{Windows}/{Core}.dll"] = Removal,
            files => files[$"ref/{Windows}/{Core}.dll"] = Original);
        var waiver = new JsonObject
        {
            ["package"] = Core, ["tfm"] = Windows, ["assembly"] = Core + ".dll", ["surface"] = "compile",
            ["rule"] = "CP0002", ["member"] = "M:Widget.Open(System.Int32)", ["reason"] = "Major redesign approved"
        };
        plan["exceptions"]!.AsArray().Add(waiver);
        var result = await fixtures.Run(plan, 0);
        Assert.Equal("Major redesign approved", result["findings"]![0]!["reason"]!.ToString());
        waiver["tfm"] = Portable;
        Assert.Single((await fixtures.Run(plan, 3))["unusedExceptions"]!.AsArray());
        waiver["tfm"] = Windows;
        waiver["reason"] = " ";
        Assert.Contains("reason", (await fixtures.Run(plan, 3))["error"]!.ToString());
    }

    [Fact]
    public async Task MissingOrIncorrectInputsNeverCountAsCompatibility()
    {
        var plan = await fixtures.Plan(Android, files => files[$"lib/{Native}/{Android}.aar"] = "");
        var package = plan["packages"]![1]!;
        var baseline = package["baseline"]!;
        baseline["version"] = "9.0.0";
        Assert.Contains("9.0.0", (await fixtures.Run(plan, 3))["packages"]![1]!["error"]!.ToString());
        baseline["version"] = "1.0.0";
        baseline["file"] = plan["packages"]![0]!["baseline"]!["file"]!.ToString();
        Assert.Contains("Expected " + Android, (await fixtures.Run(plan, 3))["packages"]![1]!["error"]!.ToString());
        baseline["file"] = "missing.nupkg";
        Assert.Contains("missing.nupkg", (await fixtures.Run(plan, 3))["packages"]![1]!["error"]!.ToString());
        package["baseline"] = null;
        Assert.Contains("Missing baseline", (await fixtures.Run(plan, 3))["packages"]![1]!["error"]!.ToString());
        package["firstRelease"] = true;
        Assert.Equal("firstRelease", (await fixtures.Run(plan, 4))["packages"]![1]!["status"]!.ToString());
    }

    [Fact]
    public async Task PartialBaselineAndUnsupportedAssetsFailClosed()
    {
        var plan = await fixtures.Plan(Android, _ => { }, files => files.Remove($"lib/{Native}/{Android}.dll"));
        Assert.Contains("net10.0-android", (await fixtures.Run(plan, 3))["packages"]![1]!["error"]!.ToString());
        plan = await fixtures.Plan(Core, files => files["runtimes/win-x64/lib/net10.0/Extra.dll"] = Original);
        Assert.Contains("runtimes", (await fixtures.Run(plan, 3))["packages"]![0]!["error"]!.ToString());
        plan = await fixtures.Plan(Core, files => files["lib/net10.0/Broken.dll"] = "");
        Assert.Equal("incomplete", (await fixtures.Run(plan, 3))["packages"]![0]!["status"]!.ToString());
    }

    public sealed class Fixtures : IAsyncLifetime
    {
        private readonly string root = RepositoryFileEnumerator.FindRepositoryRoot();
        private readonly string temp = Directory.CreateTempSubdirectory("PackageApiCompat").FullName;
        private readonly Dictionary<(string, string), byte[]> binaries = [];
        private string compiler = "";
        private string sdkVersion = "";

        public async Task InitializeAsync()
        {
            await Dotnet(root, 0, "build", "scripts/PackageApiCompat", "-c", "Release");
            // The repository allows SDK patch roll-forward. Use the same SDK as the tool build.
            string sdk = (await Dotnet(root, 0, "msbuild", "scripts/PackageApiCompat", "-getProperty:MSBuildBinPath")).Trim();
            sdkVersion = IOPath.GetFileName(sdk);
            compiler = IOPath.Combine(sdk, "Roslyn", "bincore", "csc.dll");
        }

        public Task DisposeAsync()
        {
            Directory.Delete(temp, true);
            return Task.CompletedTask;
        }

        public async Task<JsonNode> Plan(string changed, Action<Dictionary<string, string>> candidate,
            Action<Dictionary<string, string>>? baseline = null)
        {
            var packages = new JsonArray();
            foreach (string id in new[] { Core, Android })
            {
                var files = new Dictionary<string, string>
                {
                    [$"lib/{Portable}/{id}.dll"] = Original,
                    [$"lib/{(id == Core ? Windows : Native)}/{id}.dll"] = Original
                };
                if (id == changed)
                    baseline?.Invoke(files);
                var before = await Pack(id, "1.0.0", files);
                if (id == changed)
                    candidate(files);
                packages.Add(new JsonObject
                {
                    ["id"] = id, ["baseline"] = before, ["candidate"] = await Pack(id, "2.0.0", files)
                });
            }
            return new JsonObject { ["packages"] = packages, ["exceptions"] = new JsonArray() };
        }

        private async Task<JsonNode> Pack(string id, string version, Dictionary<string, string> files)
        {
            string file = IOPath.Combine(temp, $"{id}.{version}.nupkg");
            using var archive = new ZipArchive(File.Create(file), ZipArchiveMode.Create);
            using (var writer = new StreamWriter(archive.CreateEntry(id + ".nuspec").Open()))
                writer.Write($"<package><metadata><id>{id}</id><version>{version}</version><authors>Fixtures</authors><description>Test</description></metadata></package>");
            foreach (var (path, source) in files)
            {
                using var entry = archive.CreateEntry(path).Open();
                if (source.Length == 0)
                    continue;
                string name = IOPath.GetFileName(path);
                if (!binaries.TryGetValue((name, source), out var bytes))
                {
                    File.WriteAllText(IOPath.Combine(temp, "Widget.cs"), $"public class Widget {{ {source} }}");
                    await Dotnet(root, 0, compiler, "-nologo", "-target:library", "-out:" + IOPath.Combine(temp, name),
                        "-reference:" + typeof(object).Assembly.Location, IOPath.Combine(temp, "Widget.cs"));
                    bytes = File.ReadAllBytes(IOPath.Combine(temp, name));
                    binaries.Add((name, source), bytes);
                }
                entry.Write(bytes);
            }
            return new JsonObject { ["file"] = file, ["version"] = version };
        }

        public async Task<JsonNode> Restore(JsonNode package)
        {
            string version = package["version"]!.ToString();
            string project = Directory.CreateDirectory(IOPath.Combine(temp, version)).FullName;
            File.WriteAllText(IOPath.Combine(project, "Consumer.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net10.0</TargetFramework><NuGetAudit>false</NuGetAudit></PropertyGroup>
                  <ItemGroup><PackageReference Include="{Core}" Version="[{version}]" /></ItemGroup>
                </Project>
                """);
            await Dotnet(root, 0, "restore", project, "--source", temp, "--packages", IOPath.Combine(project, "cache"));
            var assets = JsonNode.Parse(File.ReadAllText(IOPath.Combine(project, "obj", "project.assets.json")))!;
            return assets["targets"]![Portable]![$"{Core}/{version}"]!;
        }

        public async Task<JsonNode> Run(JsonNode plan, int expected)
        {
            string input = IOPath.Combine(temp, "plan.json");
            string output = IOPath.Combine(temp, Guid.NewGuid() + ".json");
            File.WriteAllText(input, plan.ToJsonString());
            await Dotnet(root, expected, "scripts/PackageApiCompat/bin/Release/net10.0/PackageApiCompat.dll", input, output);
            var result = JsonNode.Parse(File.ReadAllText(output))!;
            Assert.Equal(sdkVersion, result["sdkVersion"]!.ToString());
            Assert.Equal(expected, result["exitCode"]!.GetValue<int>());
            return result;
        }

        private static async Task<string> Dotnet(string directory, int expected, params string[] args)
        {
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true
            };
            foreach (string arg in args)
                start.ArgumentList.Add(arg);
            start.Environment["DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE"] = "true";
            start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                await Task.WhenAll(output, errors).WaitAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
                throw new TimeoutException($"dotnet {args[0]} exceeded two minutes.");
            }
            string text = await output + await errors;
            Assert.True(process.ExitCode == expected, text);
            return text;
        }
    }
}
