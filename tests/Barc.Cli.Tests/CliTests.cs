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

    [Fact]
    public async Task Policy_validate_uses_the_built_in_policy_and_never_looks_for_files()
    {
        Write("barc-policy.yaml", "schema_version: 1\nautonomy: { allow_execution: true }\n");   // conventional name, must be ignored
        var (exit, output, _) = await RunAsync("policy", "validate");
        Assert.Equal(0, exit);
        Assert.Contains("built-in conservative policy applies", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Policy_validate_reads_the_environment_variable()
    {
        Write("ops/env-policy.yaml", "schema_version: 1\n");
        var (exit, output, _) = await RunWithEnvironmentAsync(new Dictionary<string, string> { ["BARC_POLICY_FILE"] = "ops/env-policy.yaml" }, "policy", "validate");
        Assert.Equal(0, exit);
        Assert.Contains("Policy is valid (sha256:", output, StringComparison.Ordinal);
        Assert.Contains("env-policy.yaml", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_global_policy_option_overrides_the_environment_variable()
    {
        Write("ops/good.yaml", "schema_version: 1\n");
        Write("ops/bad.yaml", "schema_version: 1\nautonomy: { max_auto_authorize: critical }\n");
        var environment = new Dictionary<string, string> { ["BARC_POLICY_FILE"] = "ops/bad.yaml" };

        Assert.Equal(1, (await RunWithEnvironmentAsync(environment, "policy", "validate")).ExitCode);
        var (exit, output, _) = await RunWithEnvironmentAsync(environment, "--policy", "ops/good.yaml", "policy", "validate");
        Assert.Equal(0, exit);
        Assert.Contains("good.yaml", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Policy_validate_follows_the_exit_code_contract()
    {
        Write("ops/invalid.yaml", "schema_version: 1\nproviders:\n  - { id: a, kind: direct-api, billing: api-usage, credential: { env: lower } }\n");
        var (invalidExit, _, invalidError) = await RunAsync("policy", "validate", "--path", "ops/invalid.yaml");
        Assert.Equal(1, invalidExit);
        Assert.Contains("POL0105 [providers[0].credential.env]", invalidError, StringComparison.Ordinal);

        Assert.Equal(3, (await RunAsync("policy", "validate", "--path", "ops/absent.yaml")).ExitCode);
    }

    [Fact]
    public async Task Policy_validate_rejects_a_policy_inside_the_repository()
    {
        Write("repo/barc-policy.yaml", "schema_version: 1\n");
        var (exit, _, error) = await RunAsync("policy", "validate", "--path", "repo/barc-policy.yaml", "--repository", "repo");
        Assert.Equal(1, exit);
        Assert.Contains("POL0001", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Policy_validate_json_reports_source_and_hash()
    {
        Write("ops/p.yaml", "schema_version: 1\n");
        var (exit, output, _) = await RunAsync("--policy", "ops/p.yaml", "policy", "validate", "--json");
        Assert.Equal(0, exit);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        Assert.Equal("command-line", root.GetProperty("source").GetString());
        Assert.True(root.GetProperty("valid").GetBoolean());
        Assert.StartsWith("sha256:", root.GetProperty("content_hash").GetString(), StringComparison.Ordinal);
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args) => RunWithEnvironmentAsync(new Dictionary<string, string>(), args);

    private async Task<(int ExitCode, string Output, string Error)> RunWithEnvironmentAsync(IReadOnlyDictionary<string, string> environment, params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await BarcCli.RunAsync(args, output, error, _directory, name => environment.GetValueOrDefault(name), TestContext.Current.CancellationToken);
        return (exit, output.ToString(), error.ToString());
    }
}
