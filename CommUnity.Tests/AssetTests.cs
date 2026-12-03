using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit.Sdk;

namespace CommUnity.Tests;

public sealed class AssetTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly string AppRoot = Path.Combine(RepositoryRoot, "CommUnity");
    private static readonly string RawRoot = Path.Combine(AppRoot, "Resources", "Raw");
    private static readonly Regex LocalAsset = new(
        """<(?:script|link)\b[^>]*\b(?:src|href)\s*=\s*["'](?<path>[^"']+)["']""",
        RegexOptions.IgnoreCase | RegexOptions.Singleline);

    [Fact]
    public void MauiViewsAndStylesAreWellFormedXml()
    {
        var files = new[] { Path.Combine(AppRoot, "App.xaml"), Path.Combine(AppRoot, "AppShell.xaml") }
            .Concat(Directory.GetFiles(Path.Combine(AppRoot, "Views"), "*.xaml"))
            .Concat(Directory.GetFiles(Path.Combine(AppRoot, "Controls"), "*.xaml"))
            .Concat(Directory.GetFiles(Path.Combine(AppRoot, "Resources", "Styles"), "*.xaml"))
            .ToArray();
        Assert.True(files.Length >= 25, "The app's pages or styles are missing");
        foreach (var file in files)
            XDocument.Load(file);
    }

    [Fact]
    public void MapWebViewLocalAssetsExist()
    {
        foreach (var html in Directory.GetFiles(RawRoot, "*.html"))
        {
            var references = LocalAsset.Matches(File.ReadAllText(html))
                .Select(match => match.Groups["path"].Value)
                .Where(path => !path.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            Assert.NotEmpty(references);
            foreach (var path in references)
                Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(html)!, path)),
                    $"{Path.GetFileName(html)} references missing {path}");
        }
    }

    [SkippableTheory]
    [InlineData("location-picker")]
    [InlineData("community-map")]
    [InlineData("report-map-snapshot")]
    public async Task WebViewJavaScriptParses(string name)
    {
        var result = await RunNodeAsync("--check", Path.Combine(RawRoot, $"{name}.js"));
        Assert.True(result.ExitCode == 0, result.Output);
    }

    [Theory]
    [InlineData("location-picker", "setLocationPickerOrigin")]
    [InlineData("community-map", "renderCommunityPins")]
    [InlineData("report-map-snapshot", "renderReportMapSnapshot")]
    public void WebViewAssetLoadsScriptWithNativeBridge(string name, string bridge)
    {
        var html = File.ReadAllText(Path.Combine(RawRoot, $"{name}.html"));
        var script = File.ReadAllText(Path.Combine(RawRoot, $"{name}.js"));
        Assert.Contains($"{name}.js", html);
        Assert.Contains($"window.{bridge}", script);
    }

    [SkippableFact]
    public async Task MapSelectionAndPinsWorkWithoutNetwork()
    {
        var result = await RunNodeAsync("--experimental-vm-modules",
            Path.Combine(RepositoryRoot, "CommUnity.Tests", "map_behavior.cjs"), AppRoot);
        Assert.True(result.ExitCode == 0, result.Output);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CommUnity", "CommUnity.csproj")))
                return directory.FullName;
        }
        throw new DirectoryNotFoundException("Cannot find CommUnity.csproj above the test output directory");
    }

    private static async Task<(int ExitCode, string Output)> RunNodeAsync(params string[] args)
    {
        var start = new ProcessStartInfo("node")
        {
            WorkingDirectory = AppRoot,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);

        Process process;
        try
        {
            process = Process.Start(start) ?? throw new InvalidOperationException("Node.js did not start");
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 2)
        {
            throw new Xunit.SkipException("Node.js is needed for the map asset checks");
        }

        using (process)
        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
        {
            process.StandardInput.Close();
            var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                await process.WaitForExitAsync(timeout.Token);
                return (process.ExitCode, await stdout + await stderr);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException($"Node.js timed out while checking {string.Join(' ', args)}");
            }
        }
    }
}
