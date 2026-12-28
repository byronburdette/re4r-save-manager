using System.Text.Json;

namespace RE4RSaveManager;

internal sealed record ObserverHealth(string Observer, int Protocol, string Session, string Token,
    bool Ready, bool Diagnostics, string? Failure);

internal static class ObserverProtocol
{
    public const string Version = "1.1.0";
    public const int Revision = 1;
    public const string Request = "RE4RRequest.json";
    public const string Response = "RE4RHealth.json";
    public static string Header => $"-- RE4R Save Manager observer {Version} protocol {Revision}";

    public static ObserverHealth? Read(byte[] json, string token)
    {
        var report = JsonSerializer.Deserialize<ObserverHealth>(json, JsonSerializerOptions.Web);
        if (report == null || report.Token != token || token.Length != 32 ||
            string.IsNullOrWhiteSpace(report.Session) || report.Session.Length > 128 ||
            string.IsNullOrWhiteSpace(report.Observer) || report.Observer.Length > 32)
            return null;
        return report;
    }
}
