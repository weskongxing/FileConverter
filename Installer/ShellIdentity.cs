using System;
using System.Text;
using System.Xml;

// Embedded in both the app and the MSI worker, independent of the working directory.
internal static class ShellIdentity
{
    internal static readonly string Publisher = ReadPublisher();
    private static string ReadPublisher()
    {
        using (var stream = typeof(ShellIdentity).Assembly.GetManifestResourceStream("ShellManifest.xml"))
        using (var xml = XmlReader.Create(stream))
        {
            if (!xml.ReadToFollowing("Identity")) throw new InvalidOperationException("Missing identity");
            var value = xml.GetAttribute("Publisher");
            if (String.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("Missing publisher");
            return value;
        }
    }

    internal static string RemoveCommand()
    {
        var subject = Convert.ToBase64String(Encoding.UTF8.GetBytes(Publisher));
        return "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"$ErrorActionPreference='Stop'; " +
            "$subject=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + subject + "')); " +
            "Get-AppxPackage -Name weskongxing.FileConverter | Where-Object { $_.Publisher -eq $subject } | Remove-AppxPackage\"";
    }
}
