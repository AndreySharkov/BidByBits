namespace BidByBits.Models.ViewModels;

public class PublicProfileViewModel
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public decimal AverageScore { get; set; }
    public int TotalRatings { get; set; }
    public int TotalListings { get; set; }
    public int TotalSold { get; set; }
    public DateTime MemberSince { get; set; }
    public List<RatingSummaryDto> Ratings { get; set; } = new();
    public bool CanRate { get; set; }
}
