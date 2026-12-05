namespace BidByBits.Services.Bids;

public class BidDto
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime BidAt { get; set; }
}
