using FindFix.Models;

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

    /// <summary>
    /// Fair, objective gate for doing work: the technician must actually have
    /// filled in the essentials every customer needs — a description, a known
    /// area, a phone number, and at least one live service. The rule looks at
    /// the saved profile data itself, so it cannot go stale (a service later
    /// retired by an admin, or details cleared, re-blocks the gate until the
    /// profile is fixed). Photo and qualifications stay optional, so nobody
    /// is penalised for missing extras — the same four checks apply to every
    /// technician, with no exceptions or favourites.
    /// </summary>
    public static bool CanWork(Technician? technician)
        => technician is not null
           && !string.IsNullOrWhiteSpace(technician.Description)
           && !string.IsNullOrWhiteSpace(technician.Location)
           && !string.IsNullOrWhiteSpace(technician.User?.PhoneNumber)
           && technician.Services.Any(s => s.IsActive);

    /// <summary>Short names of what is still missing, for a helpful message.</summary>
    public static List<string> MissingProfileItems(Technician? technician)
    {
        var missing = new List<string>();
        if (technician is null
            || string.IsNullOrWhiteSpace(technician.Description)) missing.Add("description");
        if (technician is null
            || string.IsNullOrWhiteSpace(technician.Location)) missing.Add("area");
        if (technician is null
            || string.IsNullOrWhiteSpace(technician.User?.PhoneNumber)) missing.Add("phone number");
        // A known area is required, matching what CompleteProfile accepts.
        // (Callers that already loaded services can pass technician.Services.)
        if (technician is null || !technician.Services.Any(s => s.IsActive)) missing.Add("a live service");
        return missing;
    }
}
