namespace BidByBits.Data.Models;

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public decimal AverageScore { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;

    // Saved default shipping address (pre-fills checkout)
    public string? ShippingName { get; set; }
    public string? ShippingPhone { get; set; }
    public string? ShippingCity { get; set; }
    public string? ShippingAddress { get; set; }

    // Navigation
    public ICollection<Item> OwnedItems { get; set; } = new List<Item>();
    public ICollection<Bid> Bids { get; set; } = new List<Bid>();
    public ICollection<Order> PurchasedOrders { get; set; } = new List<Order>();
    public ICollection<Order> SoldOrders { get; set; } = new List<Order>();
    public ICollection<CredibilityLog> CredibilityLogsAsBuyer { get; set; } = new List<CredibilityLog>();
    public ICollection<Rating> GivenRatings { get; set; } = new List<Rating>();
    public ICollection<Rating> ReceivedRatings { get; set; } = new List<Rating>();
}
