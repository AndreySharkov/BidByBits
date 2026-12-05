namespace BidByBits.Models.ViewModels;

public class RatingSummaryDto
{
    public int Score { get; set; }
    public string? Comment { get; set; }
    public string FromUser { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
