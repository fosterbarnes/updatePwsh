using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization;

const string releaseApi = "https://api.github.com/repos/PowerShell/PowerShell/releases/latest";
var forceUpdate = args is ["-force"] or ["--force"];
using var httpClient = new HttpClient();
httpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("updatePwsh", "1.0"));

try
{
    if (args.Length > 1 || (args.Length == 1 && !forceUpdate))
        throw new ArgumentException("Usage: updatePwsh [-force]");

    if (!OperatingSystem.IsWindows())
        throw new InvalidOperationException("updatePwsh can only run on Windows.");

    if (!IsAdministrator())
        return await RelaunchElevatedAsync();

    var installed = await FindPowerShellAsync();
    Console.WriteLine($"Installed PowerShell: {installed.Version} ({installed.Path})");

    var release = await GetLatestReleaseAsync(httpClient, releaseApi);
    Console.WriteLine($"Latest stable release: {release.Version}");
    if (!forceUpdate && installed.Version >= release.Version)
    {
        Console.WriteLine("PowerShell is current. No update needed.");
        return 0;
    }

    var assetName = $"PowerShell-{release.Version}-win-x64.msi";
    var asset = release.Assets.SingleOrDefault(asset => asset.Name.Equals(assetName, StringComparison.Ordinal));
    if (asset is null || !Uri.TryCreate(asset.DownloadUrl, UriKind.Absolute, out var downloadUrl) ||
        downloadUrl.Scheme != Uri.UriSchemeHttps)
        throw new InvalidOperationException($"The x64 MSI asset was not found in release {release.Version}.");

    var temporaryDirectory = Directory.CreateTempSubdirectory("updatePwsh-");
    try
    {
        var installerPath = Path.Combine(temporaryDirectory.FullName, asset.Name);
        Console.WriteLine($"Downloading {asset.Name}...");
        await DownloadAsync(httpClient, downloadUrl, installerPath);
        ConfirmAndStopShells();
        await InstallAsync(installerPath);

        var verified = await FindPowerShellAsync();
        if (verified.Version < release.Version)
            throw new InvalidOperationException(
                $"PowerShell verification found version {verified.Version}, expected {release.Version} or newer.");

        Console.WriteLine($"PowerShell updated successfully: {verified.Version} ({verified.Path})");
    }
    finally
    {
        temporaryDirectory.Delete(true);
    }

    return 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Update failed: {exception.Message}");
    return 1;
}

static bool IsAdministrator()
{
    using var identity = WindowsIdentity.GetCurrent();
    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
}

static async Task<int> RelaunchElevatedAsync()
{
    var startInfo = new ProcessStartInfo(Environment.ProcessPath!)
    {
        UseShellExecute = true,
        Verb = "runas"
    };
    foreach (var argument in Environment.GetCommandLineArgs().Skip(1))
        startInfo.ArgumentList.Add(argument);

    try
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the elevated updater.");
        await process.WaitForExitAsync();
        return process.ExitCode;
    }
    catch (System.ComponentModel.Win32Exception exception) when (exception.NativeErrorCode == 1223)
    {
        throw new InvalidOperationException("Administrator elevation was cancelled.");
    }
}

static async Task<PowerShellInstallation> FindPowerShellAsync()
{
    var candidates = new List<string>();
    var path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
    foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        candidates.Add(Path.Combine(directory.Trim(), "pwsh.exe"));

    var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    candidates.Add(Path.Combine(programFiles, "PowerShell", "7", "pwsh.exe"));
    candidates.Add(Path.Combine(programFiles, "PowerShell", "7-preview", "pwsh.exe"));

    foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
    {
        if (!File.Exists(candidate))
            continue;

        var version = await ReadVersionAsync(candidate);
        if (version.Major == 7)
            return new PowerShellInstallation(candidate, version);
    }

    throw new InvalidOperationException("PowerShell 7 (pwsh.exe) was not found on PATH or in Program Files.");
}

static async Task<Version> ReadVersionAsync(string executable)
{
    var result = await RunProcessAsync(executable, "-NoLogo", "-NoProfile", "-Command",
        "$PSVersionTable.PSVersion.ToString()");
    if (result.ExitCode != 0 || !Version.TryParse(result.Output.Trim(), out var version))
        throw new InvalidOperationException($"Could not read the PowerShell version from {executable}.");

    return version;
}

static async Task<Release> GetLatestReleaseAsync(HttpClient client, string releaseApi)
{
    await using var stream = await client.GetStreamAsync(releaseApi);
    var response = await JsonSerializer.DeserializeAsync<GitHubRelease>(stream)
        ?? throw new InvalidOperationException("GitHub returned an empty release response.");
    if (string.IsNullOrWhiteSpace(response.TagName) || !Version.TryParse(response.TagName.TrimStart('v'), out var version))
        throw new InvalidOperationException("GitHub returned an invalid PowerShell release version.");

    return new Release(version, (response.Assets ?? [])
        .Where(asset => !string.IsNullOrWhiteSpace(asset.Name) && !string.IsNullOrWhiteSpace(asset.BrowserDownloadUrl))
        .Select(asset => new ReleaseAsset(asset.Name!, asset.BrowserDownloadUrl!))
        .ToArray());
}

static async Task DownloadAsync(HttpClient client, Uri url, string destination)
{
    await using var source = await client.GetStreamAsync(url);
    await using var target = File.Create(destination);
    await source.CopyToAsync(target);
}

static async Task InstallAsync(string installerPath)
{
    Console.WriteLine("Installing PowerShell. The installer will show progress without prompts...");
    var result = await RunProcessAsync("msiexec.exe", "/package", installerPath, "/passive", "/norestart");
    if (result.ExitCode is not 0 and not 3010)
        throw new InvalidOperationException($"The PowerShell installer failed with exit code {result.ExitCode}.");
}

static void ConfirmAndStopShells()
{
    var processes = Process.GetProcessesByName("pwsh")
        .Concat(Process.GetProcessesByName("wezterm"))
        .Where(process => process.Id != Environment.ProcessId)
        .ToArray();
    if (processes.Length == 0)
        return;

    Console.WriteLine("The PowerShell installer needs all running pwsh and WezTerm processes closed:");
    foreach (var process in processes)
        Console.WriteLine($"  {process.ProcessName} (PID {process.Id})");

    Console.Write("Close them and continue? [Y/n] ");
    var answer = Console.ReadLine();
    if (!string.IsNullOrWhiteSpace(answer) && !answer.Trim().Equals("y", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Installation cancelled.");

    foreach (var process in processes)
    {
        using (process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit();
                }
            }
            catch (InvalidOperationException) when (process.HasExited) { }
        }
    }
}

static async Task<ProcessResult> RunProcessAsync(string fileName, params string[] arguments)
{
    using var process = new Process
    {
        StartInfo = new ProcessStartInfo(fileName)
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        }
    };
    foreach (var argument in arguments)
        process.StartInfo.ArgumentList.Add(argument);

    process.Start();
    var output = await process.StandardOutput.ReadToEndAsync();
    var error = await process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    return new ProcessResult(process.ExitCode, string.IsNullOrWhiteSpace(output) ? error : output);
}

sealed record GitHubRelease(
    [property: JsonPropertyName("tag_name")] string? TagName,
    [property: JsonPropertyName("assets")] GitHubAsset[]? Assets);

sealed record GitHubAsset(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("browser_download_url")] string? BrowserDownloadUrl);
record Release(Version Version, ReleaseAsset[] Assets);
record ReleaseAsset(string Name, string DownloadUrl);
record PowerShellInstallation(string Path, Version Version);
record ProcessResult(int ExitCode, string Output);
