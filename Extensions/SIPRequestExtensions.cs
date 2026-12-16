using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using SIPSorcery.SIP;

namespace PortableVoicemail.Services;

public class CallerIdentity(string? number, string? name, string? identityHash, string? address)
{
    public string? Number => number;
    public string? Name => name;
    
    public string? IdentityHash => identityHash;
    
    public string? Address => address;

    [JsonIgnore]
    public string? Handle => !string.IsNullOrWhiteSpace(this.Name) ? $"{this.Name} [{this.Number}]" : this.Number;
}

/// <summary>Extraction helpers for caller identity on incoming SIP requests.</summary>
public static class SIPRequestExtensions
{
    public static CallerIdentity GetCallerIdentity(this SIPRequest request)
    {
        var number = request.Header.From?.FromUserField?.URI?.User;
        var name = string.IsNullOrWhiteSpace(request.Header.From?.FromName) ? null : request.Header!.From!.FromName;
        var id = CalculateIdHash(request);

        var address = request.Header.From?.FromUserField?.URI.CanonicalAddress;
        
        return new CallerIdentity(number, name, id, address);
    }
    
    private static readonly string[] IdHeaders =
    [
        "P-Called-Party-ID", // fritzbox
        "X-Eventphone-Id" // eventphone
    ];

    private static string? CalculateIdHash(SIPRequest request)
    {

        var id = request.Header.From?.FromUserField?.URI?.CanonicalAddress;
        
        var headerId = IdHeaders
            .Select(name => request.Header.GetUnknownHeaderValue(name))
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

        if (headerId != null)
        {
            id = headerId;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(id.Trim()));
        return Convert.ToHexString(hash);
    }
}
