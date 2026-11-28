namespace BidByBits.Data.Models;

public class ItemImage
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string AltText { get; set; } = string.Empty;
    public int DisplayOrder { get; set; } = 0;
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public Item Item { get; set; } = null!;
}
