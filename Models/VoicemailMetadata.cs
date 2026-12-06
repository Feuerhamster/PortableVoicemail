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
    
    public Guid Id { get; set; }
    public CallerIdentity CallerIdentity { get; set; }
    public DateTime Timestamp { get; set; }
    public string SipCallId { get; set; }
    public string Codec { get; set; }
}

public class VoicemailMetadata(StoredVoicemailMetadata storedMeta, bool isVoicemail, bool isSeen, string? audioPath) : 
    StoredVoicemailMetadata(storedMeta.CallerIdentity, storedMeta.SipCallId, storedMeta.Codec)
{
    public bool IsVoicemail { get; } = isVoicemail;
    public bool IsSeen {  get; } =  isSeen;
    public string? AudioPath {  get; } = audioPath;
}

public record VoicemailDraft(Guid Id, string Directory, string AudioFilePath);