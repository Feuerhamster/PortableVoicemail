using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Resources;
using PortableVoicemail.Utils;
using QRCoder;

namespace PortableVoicemail.Services;

public interface INtfyService
{
    public Task<Result> SendNotification(VoicemailMetadata metadata, CancellationToken ct = default);

    public PngByteQRCode GetQrCode();
    
    public string FullTopic { get; }
    
    public Uri TopicUrl { get; }
    
    public bool IsEnabled { get; }
    public string? PublicWebinterfaceUrl { get; }
}

public class NtfyService : INtfyService
{
    private readonly HttpClient _httpClient;
    
    private readonly NtfyConfig _config;
    
    private readonly IKeyService _keyService;

    public string FullTopic { get; }

    public bool IsEnabled => _config.Enabled;
    
    public Uri TopicUrl { get; private set; }
    
    public string? PublicWebinterfaceUrl { get; private set; }

    private readonly IStringLocalizer<Translations> _localizer;

    public NtfyService(HttpClient httpClient, IOptions<NtfyConfig> options, IKeyService keyService, IStringLocalizer<Translations> localizer)
    {
        this._config = options.Value;
        this._keyService = keyService;
        this._localizer = localizer;

        this._httpClient = httpClient;

        this._httpClient.BaseAddress = new Uri(this._config.Url);
        this._httpClient.Timeout = TimeSpan.FromSeconds(10);

        this.FullTopic = this.GenerateSecureTopic(this._config.TopicName);

        this.TopicUrl = new Uri(this._httpClient.BaseAddress, this.FullTopic);
        
        this.PublicWebinterfaceUrl = this._config.PublicWebinterfaceUrl;
        
        if (!string.IsNullOrWhiteSpace(this._config.Token))
        {
            this._httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", this._config.Token);
        }
    }

    private const int TopicSuffixBytes = 8;
    
    public string GenerateSecureTopic(string topicName)
    {
        var hash = HMACSHA256.HashData(this._keyService.NtfySecret, Encoding.UTF8.GetBytes($"ntfy-topic:{topicName}"));
        
        var suffix = Convert.ToHexString(hash.AsSpan(0, TopicSuffixBytes));

        return $"{topicName}_{suffix}";
    }

    public PngByteQRCode GetQrCode()
    {
        using var generator = new QRCodeGenerator();

        var ntfyHandlerUri = new UriBuilder()
        {
            Scheme = "ntfy",
            Host = this.TopicUrl.Host,
            Path = this.TopicUrl.AbsolutePath
        };
        
        var data = generator.CreateQrCode(ntfyHandlerUri.ToString(), QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data);
    }

    public async Task<Result> SendNotification(VoicemailMetadata metadata, CancellationToken ct = default)
    {
        if (!this._config.Enabled) return Result.Ok();
        
        var message = 
            metadata.IsVoicemail
                ? this._localizer.GetString("Notifications.VoicemailBody", metadata.CallerIdentity.Handle)
                : this._localizer.GetString("Notifications.MissedCallBody", metadata.CallerIdentity.Handle);

        var payload = new NtfyMessage()
        {
            Topic = this.FullTopic,
            Title = this._localizer.GetString("Notifications.Title"),
            Message = message,
        };

        if (_config.PublicWebinterfaceUrl != null)
        {
            payload.Click = _config.GetNotificationClickUrl(metadata.Id);
        }

        using var response = await this._httpClient.PostAsJsonAsync(string.Empty, payload, cancellationToken: ct);

        if (response.IsSuccessStatusCode)
        {
            return Result.Ok();
        }
        else
        {
            return Result.Failure(response.ReasonPhrase ?? $"HTTP {(int)response.StatusCode}");
        }
    }
    
    private sealed class NtfyMessage
    {
        [JsonPropertyName("topic")]
        public string Topic { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("message")]
        public string Message { get; set; } = string.Empty;

        [JsonPropertyName("click")]
        public string? Click { get; set; }
    }
}