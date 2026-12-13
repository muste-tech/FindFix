namespace FindFix.Services;

/// <summary>
/// Rules that stop one account from acting as both sides of a job.
/// A technician may hire other technicians, but never themselves: a self-job
/// would let one person message themselves, complete their own work and leave
/// themselves a review, which would corrupt their public rating.
/// </summary>
public static class AccountRules
{
    /// <summary>True when both ids point at the same account.</summary>
    public static bool IsSameAccount(string? firstUserId, string? secondUserId)
        => !string.IsNullOrWhiteSpace(firstUserId)
           && !string.IsNullOrWhiteSpace(secondUserId)
           && string.Equals(firstUserId, secondUserId, StringComparison.Ordinal);

    /// <summary>
    /// True when this viewer may send a job request to this technician.
    /// Guests (no id) are judged by the caller's other checks, not this rule.
    /// </summary>
    public static bool CanHireTechnician(string? viewerUserId, string? technicianUserId)
        => !IsSameAccount(viewerUserId, technicianUserId);
}
