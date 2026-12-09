using Microsoft.AspNetCore.Mvc;
using PortableVoicemail.Models;
using PortableVoicemail.Services;

namespace PortableVoicemail.Controllers;

[Route("/")]
public class MessagesController(IStorageService storage) : Controller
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
}