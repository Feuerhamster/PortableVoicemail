using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;
using PortableVoicemail.Services;
using PortableVoicemail.Utils;

namespace PortableVoicemail.Controllers;

[Route("/")]
[Authorize]
public class MessagesController(IStorageService storage, ILogger<MessagesController> logger, IWebHostEnvironment env) : Controller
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
    
    [HttpGet("{id:guid}/audio")]
    public async Task<IActionResult> GetAudioFile(Guid id)
    {
        var result = await storage.GetVoicemail(id);
        if (result.IsFailed || result.Value?.AudioPath == null)
        {
            return NotFound(result);
        }
        
        var path = Path.Combine(env.ContentRootPath, result.Value!.AudioPath);
        
        if (!System.IO.File.Exists(path))
        {
            return NotFound(result);
        }
        
        return PhysicalFile(path, "audio/wav", enableRangeProcessing: true);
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
}