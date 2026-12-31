using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace DotPlanner.Web;

internal static class LocalDevelopmentDatabase
{
    public static async Task StartIfNeededAsync(IHostEnvironment environment, IConfiguration configuration)
    {
        if (!environment.IsDevelopment()
            || !configuration.GetValue<bool>("LocalDevelopmentDatabase:Start")
            || !UsesPostgreSql(configuration))
        {
            return;
        }

        var composeFile = FindComposeFile(environment.ContentRootPath);
        var repositoryRoot = Directory.GetParent(Path.GetDirectoryName(composeFile)!)!.FullName;
        var startInfo = new ProcessStartInfo("docker")
        {
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("compose");
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add(composeFile);
        startInfo.ArgumentList.Add("up");
        startInfo.ArgumentList.Add("--detach");
        startInfo.ArgumentList.Add("--wait");
        startInfo.ArgumentList.Add("database");

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("Could not start Docker Compose for the local PostgreSQL database.");
            }

            await process.WaitForExitAsync();
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException(
                "Docker is required to start the local PostgreSQL database. Install Docker and ensure it is running.",
                exception);
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Docker Compose could not start the local PostgreSQL database (exit code {process.ExitCode}). See Docker output above.");
        }
    }

    private static bool UsesPostgreSql(IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"]?.Trim();
        return string.IsNullOrEmpty(provider)
            || provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase)
            || provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase);
    }

    private static string FindComposeFile(string contentRoot)
    {
        var directory = new DirectoryInfo(contentRoot);
        while (directory is not null)
        {
            var composeFile = Path.Combine(directory.FullName, "deploy", "docker-compose.local.yml");
            if (File.Exists(composeFile))
            {
                return composeFile;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate deploy/docker-compose.local.yml to start the local PostgreSQL database.");
    }
}