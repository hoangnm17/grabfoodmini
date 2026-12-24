namespace UserService.Domain;

public class UserProfile
{
    public string UserId { get; set; } = "";
    public string? LegacyId { get; set; }
    public string FullName { get; set; } = "";
    public string Address { get; set; } = "";
    public string Avatar { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public void Update(string fullName, string address, string avatar)
    {
        if (fullName.Length > 200 || address.Length > 1000 || avatar.Length > 2000)
            throw new ArgumentException("Profile field too long");
        FullName = fullName;
        Address = address;
        Avatar = avatar;
        UpdatedAt = DateTime.UtcNow;
    }
}
