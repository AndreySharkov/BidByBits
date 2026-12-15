using System.ComponentModel.DataAnnotations;

namespace BidByBits.Data.Models.Dtos;

public class LoginRequestDto
{
    [Display(Name = "Email")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Password")]
    [Required(ErrorMessage = "The {0} field is required.")]
    public string Password { get; set; } = string.Empty;
}
