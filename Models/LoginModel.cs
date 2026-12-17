using System.ComponentModel.DataAnnotations;

namespace PortableVoicemail.Models;

public class LoginModel
{
    [Display(Name = "Page.Login.Password")]
    [Required(ErrorMessage = "Page.Login.Error.Required")]
    [StringLength(2000, ErrorMessage = "Page.Login.Error.Length")]
    public string Password { get; set; }
}