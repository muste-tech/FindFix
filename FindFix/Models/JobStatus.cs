 namespace FindFix.Models;
 public enum JobStatus
    {
        // NOTE: persisted by name/value in the database, so `pending` keeps its
        // lowercase spelling — renaming would churn stored data. New members
        // should be PascalCase; use JobStatus.pending for the first one.
        pending = 0,
        Accepted,
        Declined,
        InProgress,
        Completed,
        Cancelled
    }
