namespace FindFix.Services;

/// <summary>
/// Named constants for the handful of "system" accounts the admin dashboard
/// hides from the customer list. Kept in one place so the magic string only
/// lives here (it used to be inlined in a LINQ query).
/// </summary>
public static class AdminExclusions
{
    /// <summary>The seeded admin account that should not appear as a customer.</summary>
    public const string SystemEmail = "admin@findfix.test";
}
