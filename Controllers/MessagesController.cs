using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Services;
using PortableVoicemail.Utils;

namespace PortableVoicemail.Controllers;

[Route("/")]
public class MessagesController(IStorageService storage, IStatusService status, INtfyService ntfy, ILogger<MessagesController> logger, IOptions<VoicemailConfig> voicemailConfig, IMemoryCache cache) : Controller
{
    [HttpGet("")]
    public async Task<ActionResult<IReadOnlyList<VoicemailMetadata>>> Index()
    {
        var voicemails = await storage.ListVoicemails();

        if (voicemails.IsFailed)
        {
            return BadRequest();
        }
        
        return View(voicemails.Value);
    }
    
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id)
    {
        var result = await storage.GetVoicemail(id);
        if (result.IsFailed)
        {
            return NotFound(result);
        }
        
        var markResult = await storage.SetReadMarker(id, true);
        if (markResult.IsFailed)
        {
            logger.LogWarning("Could not mark message {Id} as read: {Details}", id, markResult.FailureDetails);
        }

        return View(result.Value);
    }
    
    [HttpPost("{id:guid}/unread")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unread(Guid id)
    {
        var result = await storage.GetVoicemail(id);
        if (result.IsFailed)
        {
            return NotFound(result);
        }
        
        var markResult = await storage.SetReadMarker(id, false);
        if (markResult.IsFailed)
        {
            logger.LogWarning("Could not mark message {Id} as read: {Details}", id, markResult.FailureDetails);
        }

        return Redirect("/");
    }
    
    [HttpPost("{id:guid}/delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = storage.DeleteVoicemailDirectory(id);
        if (result.IsFailed)
        {
            return NotFound(result);
        }
        
        return Redirect("/");
    }
    
    [HttpPost("status/delete-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAll()
    {
        var result = storage.DeleteAllMessages();
        if (result.IsFailed)
        {
            return BadRequest(result);
        }
        
        return Redirect("/");
    }
    
    [HttpGet("status")]
    public async Task<IActionResult> Status()
    {
        return View(status.GetStatus());
    }

    private const string QRCacheKey = "ntfy:qr";
    
    [HttpGet("status/ntfyqr")]
    public IActionResult GetNtfyQr()
    {
        if (cache.TryGetValue<byte[]>(QRCacheKey, out var cachedGraphic))
        {
            return File(cachedGraphic, "image/png");
        }
        
        var imageBytes = ntfy.GetQrCode();

        var graphic = imageBytes.GetGraphic(10);

        cache.Set(QRCacheKey, graphic);
        
        return File(graphic, "image/png");
    }
    
    [HttpGet("status/greeting")]
    public async Task<IActionResult> GetGreetingAudio()
    {
        var greetingPath = System.IO.File.Exists(voicemailConfig.Value.GreetingPath) ? voicemailConfig.Value.GreetingPath : voicemailConfig.Value.GreetingFallbackPath;
        var loadResult = await System.IO.File.ReadAllBytesAsync(greetingPath);
        
        
        return File(loadResult, "audio/wav");
    }

}