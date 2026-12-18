using Microsoft.Extensions.Configuration;

namespace GrabFood.Messaging;

public static class FaultHooks
{
    // Opt-in, integration tests only. Marker on a mounted directory survives process restart.
    public static void CrashOnce(IConfiguration config, string point, string id)
    {
        if (config["Fault:Point"] != point || config["Fault:Enabled"] != "true")
            return;
        var directory = config["Fault:Directory"] ?? "/faults";
        Directory.CreateDirectory(directory);
        try
        {
            using var marker = new FileStream(
                Path.Combine(directory, point + ".once"),
                FileMode.CreateNew
            );
        }
        catch (IOException)
        {
            return;
        }
        Environment.Exit(197);
    }
}
