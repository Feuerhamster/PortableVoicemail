using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Utils;

namespace PortableVoicemail.Services;

public interface IStorageService
{
    public Task<Result> SetReadMarker(Guid id, bool isSeen);
    public Result<VoicemailDraft> CreateVoicemailDraft();
    public Task<Result> SaveVoicemail(StoredVoicemailMetadata meta);
    public Task<Result<IReadOnlyList<VoicemailMetadata>>> ListVoicemails();
    public Task<Result<VoicemailMetadata>> GetVoicemail(Guid id);
    public Result DeleteAllMessagesAsync();
    
    public Result DeleteVoicemailAudioFile(Guid id);
    
    public Result DeleteVoicemailDraft(Guid id);
}

public class StorageService(IOptions<VoicemailConfig> config, ILogger<StorageService> logger, IMemoryCache cache) : IStorageService
{
    private readonly string _dataDir = Path.GetFullPath(config.Value.DataDir);
    
    private string VoicemailDirectory(Guid id) => Path.Combine(_dataDir, id.ToString());
    
    private string VoicemailCacheKey(Guid id) => $"voicemail_meta:{id.ToString()}";

    private string AudioFilePath(Guid id) => Path.Combine(VoicemailDirectory(id), "recording.wav");

    private const string VoicemailMetadataFileName = "voicemail_metadata.json";
    
    private string MetadataPath(Guid id) => Path.Combine(VoicemailDirectory(id), VoicemailMetadataFileName);
    private string ReadMarkerPath(Guid id) => Path.Combine(VoicemailDirectory(id), ".read");
    
    public Result<VoicemailDraft> CreateVoicemailDraft()
    {
        try
        {
            Directory.CreateDirectory(_dataDir);
            var id = Guid.NewGuid();
            
            var dir = this.VoicemailDirectory(id);
            Directory.CreateDirectory(dir);
            
            return Result<VoicemailDraft>.Success(new VoicemailDraft(id, dir, this.AudioFilePath(id)));
        }
        catch (Exception e)
        {
            return Result<VoicemailDraft>.Failure(e);
        }
    }

    public async Task<Result> SaveVoicemail(StoredVoicemailMetadata meta)
    {
        var dir = this.VoicemailDirectory(meta.Id);
        if (!Directory.Exists(dir))
        {
            return Result.Failure($"not_found");
        }

        try
        {
            await File.WriteAllTextAsync(this.MetadataPath(meta.Id), JsonSerializer.Serialize(meta));
            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }
    
    public async Task<Result<IReadOnlyList<VoicemailMetadata>>> ListVoicemails()
    {
        if (!Directory.Exists(_dataDir))
        {
            return Result<IReadOnlyList<VoicemailMetadata>>.Success([]);
        }
        
        var voicemails = new List<VoicemailMetadata>();
        
        foreach (var dir in Directory.EnumerateDirectories(_dataDir))
        {
            var dirName = Path.GetFileName(dir);

            if (!Guid.TryParse(dirName, out var id)) continue;

            var voicemail = await this.GetVoicemail(id);
            
            if (voicemail.IsFailed) continue;
            
            voicemails.Add(voicemail.Value!);
        }

        return Result<IReadOnlyList<VoicemailMetadata>>.Success(voicemails.OrderByDescending(m => m.Timestamp).ToList());
    }

    public async Task<Result<VoicemailMetadata>> GetVoicemail(Guid id)
    {
        var cacheKey = this.VoicemailCacheKey(id);
        if (cache.TryGetValue<VoicemailMetadata>(cacheKey, out var cachedVoicemail))
        {
            return new Result<VoicemailMetadata>(cachedVoicemail);
        }

        var voicemail = await this.ResolveVoicemail(id);

        if (voicemail.IsFailed)
        {
            return Result<VoicemailMetadata>.Failure(voicemail);
        }
        
        cache.Set(this.VoicemailCacheKey(id), voicemail.Value);
        
        return Result<VoicemailMetadata>.Success(voicemail.Value);
    }
    
    private async Task<Result<VoicemailMetadata>> ResolveVoicemail(Guid id)
    {
        var voicemailDir = this.VoicemailDirectory(id);
        var metadataDir = this.MetadataPath(id);
        
        if (!Path.Exists(voicemailDir) || !File.Exists(metadataDir))
        {
            return Result<VoicemailMetadata>.Failure("not_found");
        }
        
        try
        {
            var rawMetadata = await File.ReadAllTextAsync(metadataDir);
            var storedMeta = JsonSerializer.Deserialize<StoredVoicemailMetadata>(rawMetadata);
            if (storedMeta is null)
            {
                return Result<VoicemailMetadata>.Failure("not_found");
            }
            
            var hasAudio = Path.Exists(this.AudioFilePath(id));
            var isSeen = Path.Exists(this.ReadMarkerPath(id));

            var audioPath = hasAudio ? this.AudioFilePath(id) : null;

            var voicemailMeta = new VoicemailMetadata(storedMeta, hasAudio, isSeen, audioPath);

            return new Result<VoicemailMetadata>(voicemailMeta);
        }
        catch (Exception e)
        {
            // one broken folder must not hide the others
            logger.LogWarning("Skipping message folder {Dir}: {Message}", voicemailDir, e.Message);
            return  Result<VoicemailMetadata>.Failure(e);
        }
    }
    
    public async Task<Result> SetReadMarker(Guid id, bool isSeen)
    {
        var folderPath = this.VoicemailDirectory(id);
        if (!Directory.Exists(folderPath))
        {
            return Result.Failure($"not_found");
        }

        var markerPath = this.ReadMarkerPath(id);
        
        try
        {
            if (isSeen)
            {
                await File.WriteAllTextAsync(markerPath, string.Empty);
            }
            else
            {
                File.Delete(markerPath);
            }
            
            cache.Remove(this.VoicemailCacheKey(id));
            
            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }
    
    public Result DeleteMessageAsync(Guid id)
    {
        var dir = this.VoicemailDirectory(id);
        if (!Directory.Exists(dir))
        {
            return Result.Failure($"not_found");
        }

        try
        {
            Directory.Delete(dir, recursive: true);
            
            cache.Remove(this.VoicemailCacheKey(id));
            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }
    
    public Result DeleteAllMessagesAsync()
    {
        try
        {
            if (!Directory.Exists(_dataDir)) return Result.Ok();
            foreach (var folder in Directory.EnumerateDirectories(_dataDir))
            {
                Directory.Delete(folder, recursive: true);
            }

            if (cache is MemoryCache concrete)
            {
                concrete.Clear();
            }

            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }

    public Result DeleteVoicemailAudioFile(Guid id)
    {
        var audioPath = this.AudioFilePath(id);

        if (!File.Exists(audioPath))
        {
            return Result.Ok(); // nothing to delete — the promise "file is gone" holds
        }

        try
        {
            File.Delete(audioPath);
            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }

    public Result DeleteVoicemailDraft(Guid id)
    {
        var dir = this.VoicemailDirectory(id);

        if (!Directory.Exists(dir))
        {
            return Result.Ok(); // already gone — deleting twice is not an error for a draft
        }

        try
        {
            Directory.Delete(dir, recursive: true);
            cache.Remove(this.VoicemailCacheKey(id));
            return Result.Ok();
        }
        catch (Exception e)
        {
            return Result.Failure(e);
        }
    }
}