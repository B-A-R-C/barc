using System.Text.Json;

namespace Barc.Cli.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("barc-cli-tests-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public async Task Help_lists_the_commands()
    {
        var (exit, output, _) = await RunAsync("--help");
        Assert.Equal(0, exit);
        Assert.Contains("version", output, StringComparison.Ordinal);
        Assert.Contains("config", output, StringComparison.Ordinal);
        Assert.Contains("does not analyze, modify or publish", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Version_prints_the_semantic_version()
    {
        var (exit, output, _) = await RunAsync("version");
        Assert.Equal(0, exit);
        Assert.StartsWith("barc 0.1.0-alpha", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Version_json_is_machine_readable()
    {
        var (exit, output, _) = await RunAsync("version", "--json");
        Assert.Equal(0, exit);
        using var document = JsonDocument.Parse(output);
        Assert.StartsWith("0.1.0", document.RootElement.GetProperty("version").GetString(), StringComparison.Ordinal);
        Assert.Equal(1, document.RootElement.GetProperty("schema_version").GetInt32());
        Assert.Equal(1, document.RootElement.GetProperty("supported_schema_versions")[0].GetInt32());
        Assert.DoesNotContain("\\u002B", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Missing_command_is_a_usage_error()
    {
        var (exit, _, error) = await RunAsync();
        Assert.Equal(2, exit);
        Assert.Contains("barc --help", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_commands_are_usage_errors()
    {
        var (exit, _, error) = await RunAsync("merge-everything");
        Assert.Equal(2, exit);
        Assert.Contains("barc --help", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_uses_the_conventional_path_by_default()
    {
        Write(".barc/config.yaml", "schema_version: 1\n");
        var (exit, output, _) = await RunAsync("config", "validate");
        Assert.Equal(0, exit);
        Assert.Contains("Configuration is valid", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_reports_errors_with_location_and_exit_code_1()
    {
        Write("custom.yaml", "schema_version: 1\npaths:\n  allowed: [\".github/**\"]\n");
        var (exit, output, error) = await RunAsync("config", "validate", "--path", "custom.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Configuration is invalid", output, StringComparison.Ordinal);
        Assert.Contains("custom.yaml:3:13: error CFG0107 [paths.allowed[0]]", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validate_json_output_is_machine_readable()
    {
        Write("bad.yaml", "schema_version: 1\nretry: { backoff: soon }\n");
        var (exit, output, _) = await RunAsync("config", "validate", "-p", "bad.yaml", "--json");
        Assert.Equal(1, exit);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("schema_version").GetInt32());
        Assert.False(root.GetProperty("valid").GetBoolean());
        var diagnostic = Assert.Single(root.GetProperty("diagnostics").EnumerateArray());
        Assert.Equal("CFG0102", diagnostic.GetProperty("code").GetString());
        Assert.Equal("error", diagnostic.GetProperty("severity").GetString());
        Assert.Equal("retry.backoff", diagnostic.GetProperty("path").GetString());
        Assert.Equal(2, diagnostic.GetProperty("line").GetInt64());
    }

    [Fact]
    public async Task Validate_returns_3_when_the_file_is_missing()
    {
        var (exit, output, _) = await RunAsync("config", "validate", "--path", "absent.yaml");
        Assert.Equal(3, exit);
        Assert.Contains("could not be read", output, StringComparison.Ordinal);
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private async Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await BarcCli.RunAsync(args, output, error, _directory, TestContext.Current.CancellationToken);
        return (exit, output.ToString(), error.ToString());
    }
}
