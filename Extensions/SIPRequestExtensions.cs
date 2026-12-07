using System.Text;
using SIPSorcery.SIP;

namespace PortableVoicemail.Services;

public class CallerIdentity(string? number, string? name)
{
    public string? Number => number;
    public string? Name => name;

    public string? Handle => !string.IsNullOrWhiteSpace(this.Name) ? $"{this.Name} [{this.Number}]" : this.Number;
}

/// <summary>Extraction helpers for caller identity on incoming SIP requests.</summary>
public static class SIPRequestExtensions
{
    public static CallerIdentity GetCallerIdentity(this SIPRequest request)
    {
        var number = request.Header.From?.FromUserField?.URI?.User;
        var name = string.IsNullOrWhiteSpace(request.Header.From?.FromName) ? null : request.Header!.From!.FromName;
        return new CallerIdentity(number, name);
    }
}
