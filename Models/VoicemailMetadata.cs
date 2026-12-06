using PortableVoicemail.Services;

namespace PortableVoicemail.Models;

public class StoredVoicemailMetadata
{
    public StoredVoicemailMetadata()
    {

    }

    public StoredVoicemailMetadata(CallerIdentity caller, string sipId, string codec)
    {
        this.Id = Guid.NewGuid();
        this.CallerIdentity = caller;
        this.Timestamp =  DateTime.UtcNow;
        this.SipCallId = sipId;
        this.Codec = codec;
    }

    /// <summary>Sets all fields explicitly — used when finalizing a call, so the draft's id
    /// and the actual call time are preserved instead of being regenerated.</summary>
    public StoredVoicemailMetadata(Guid id, CallerIdentity caller, DateTime timestamp, string sipId, string codec)
    {
        this.Id = id;
        this.CallerIdentity = caller;
        this.Timestamp = timestamp;
        this.SipCallId = sipId;
        this.Codec = codec;
    }
    
    public Guid Id { get; set; }
    public CallerIdentity CallerIdentity { get; set; }
    public DateTime Timestamp { get; set; }
    public string SipCallId { get; set; }
    public string Codec { get; set; }
}

public class VoicemailMetadata(StoredVoicemailMetadata storedMeta, bool isVoicemail, bool isSeen, string? audioPath) :
    StoredVoicemailMetadata(storedMeta.Id, storedMeta.CallerIdentity, storedMeta.Timestamp, storedMeta.SipCallId, storedMeta.Codec)
{
    public bool IsVoicemail { get; } = isVoicemail;
    public bool IsSeen {  get; } =  isSeen;
    public string? AudioPath {  get; } = audioPath;
}

public record VoicemailDraft(Guid Id, string Directory, string AudioFilePath);