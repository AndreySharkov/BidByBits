namespace BidByBits.Data.Models;

public class JwtAuthOptions
{
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "BidByBits";
    public string Audience { get; set; } = "BidByBitsUsers";
    public int ExpiryMinutes { get; set; } = 60;
}
