using System.Diagnostics;

namespace GameOasis.Shared.EngineSwitching;

/// <summary>A selected child process. Protocol handling and shutdown belong to the caller.</summary>
public sealed class EngineLaunch
{
    private readonly Action<string, object> write;
    public Process Process { get; }
    public int Primary { get; }
    public string Executable { get; }
    public string StatusPath { get; }

    internal EngineLaunch(Process process, int primary, string executable, string statusPath, Action<string, object> write)
    { Process = process; Primary = primary; Executable = executable; StatusPath = statusPath; this.write = write; }

    public void WriteStatus(string state, int? exitCode = null) => write(StatusPath, new
    {
        schemaVersion = 1, state, runningPrimary = Primary, wrapperPid = Environment.ProcessId,
        enginePid = Process.Id, executable = Executable, updatedUtc = DateTimeOffset.UtcNow, exitCode,
    });
}
