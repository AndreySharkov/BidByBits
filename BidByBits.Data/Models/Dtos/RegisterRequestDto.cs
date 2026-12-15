using System.ComponentModel.DataAnnotations;

namespace BidByBits.Data.Models.Dtos;

public class RegisterRequestDto
{
    [Display(Name = "Email")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address.")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Password")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [MinLength(8, ErrorMessage = "The field {0} must be a string or array type with a minimum length of '{1}'.")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "DisplayName")]
    [Required(ErrorMessage = "The {0} field is required.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "The field {0} must be a string with a maximum length of {1} and a minimum length of {2}.")]
    public string DisplayName { get; set; } = string.Empty;

    [Display(Name = "Role")]
    [Required(ErrorMessage = "The {0} field is required.")]
    public string Role { get; set; } = string.Empty; // "Buyer" or "Seller"
}