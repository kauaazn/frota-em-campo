using System.Diagnostics;

namespace FrotaEmCampo.Tests.Infrastructure;

/// <summary>Cached, one-time check so Docker-dependent tests can skip themselves gracefully.</summary>
public static class DockerAvailability
{
    public static readonly bool IsAvailable = Check();

    private static bool Check()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("docker", "info")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            });

            if (process is null)
                return false;

            process.WaitForExit(5000);
            return process.HasExited && process.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }
}
