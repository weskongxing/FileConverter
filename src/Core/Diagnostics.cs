namespace FileConverter.Diagnostics;
public static class Debug
{
    public static event System.Action<string> Message;
    public static void Log(string message) => Message?.Invoke(message);
    public static void LogError(string message) => Log(message);
}
