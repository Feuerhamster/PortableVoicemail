using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Services;
using PortableVoicemail.Utils;

namespace PortableVoicemail.Controllers;

[Route("status")]
[Authorize]
public class StatusController(IStorageService storage, IStatusService status, INtfyService ntfy, IOptions<VoicemailConfig> voicemailConfig, IMemoryCache cache, IWebHostEnvironment env) : Controller
{
    [HttpGet("healthcheck")]
    [AllowAnonymous]
    public IActionResult Healthcheck()
    {
        var s = status.GetStatus();

        if (!s.IsRegistered || s.LastError != null)
        {
            return new StatusCodeResult(503);
        }
        
        return Ok();
    }
        
    [HttpGet("")]
    public IActionResult Status()
    {
        return View(status.GetStatus());
    }
    
    [HttpPost("delete-all")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteAll()
    {
        var result = storage.DeleteAllMessages();
        if (result.IsFailed)
        {
            return BadRequest(result);
        }
        
        return Redirect("/");
    }

    private const string QRCacheKey = "ntfy:qr";
    
    [HttpGet("ntfyqr")]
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
    
    [HttpGet("greeting")]
    public IActionResult GetGreetingAudio()
    {
        var greetingPath = System.IO.File.Exists(voicemailConfig.Value.GreetingPath) ? voicemailConfig.Value.GreetingPath : voicemailConfig.Value.GreetingFallbackPath;
        
        var absolute= Path.Combine(env.ContentRootPath, greetingPath);
        
        return PhysicalFile(absolute, "audio/wav", enableRangeProcessing: true);
    }

}