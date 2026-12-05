namespace BidByBits.Models.ViewModels;

public class ProfileViewModel
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public decimal AverageScore { get; set; }
    public int TotalRatings { get; set; }
    public int TotalListings { get; set; }
    public int TotalSold { get; set; }
    public DateTime CreatedAt { get; set; }
}
