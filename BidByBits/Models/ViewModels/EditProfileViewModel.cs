namespace BidByBits.Models.ViewModels;

public class EditProfileViewModel
{
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Saved default shipping address (pre-fills checkout)
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public string? ShippingCity { get; set; }
    public string? ShippingAddress { get; set; }
}
