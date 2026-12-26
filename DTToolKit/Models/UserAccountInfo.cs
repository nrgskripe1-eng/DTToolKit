#nullable enable

namespace DTToolKit.Models
{
    public sealed record UserAccountInfo(
        string DisplayName,
        string? AccountTypeLabel,
        string? ProfilePicturePath);
}
