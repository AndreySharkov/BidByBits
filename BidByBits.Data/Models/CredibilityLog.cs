namespace BidByBits.Data.Models;

public class CredibilityLog
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public bool Refused { get; set; }
    public bool ProofGiven { get; set; } = false;
    public bool Resolved { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // The buyer whose refusal is being logged (matches the UserId column that
    // already exists in the CredibilityLogs table and its FK to Users).
    public int? UserId { get; set; }

    // Navigation
    public Order Order { get; set; } = null!;
}
