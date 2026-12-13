namespace FindFix.Models;
public class JobRequest
{
    public int Id {get; set;}

    public int CustomerId {get; set;}
    public Customer Customer {get; set;}= null!;
    public int TechnicianId{get; set;}
    public Technician Technician {get; set;}= null!;
    public int ServiceId {get; set;}
    public Service Service {get; set;}= null!;
     public Review? Review {get; set;}

    /// <summary>The customer and technician conversation about this job.</summary>
    public List<JobMessage> Messages {get; set;} = new();
    public string Description {get; set;} = string.Empty;
    public string Location {get; set;} = string.Empty;
    public JobStatus Status {get; set;} = JobStatus.pending;

    /// <summary>Why the technician turned the job down; shown to the customer.</summary>
    public string? DeclineReason {get; set;}

    /// <summary>Why the customer cancelled; shown to the technician.</summary>
    public string? CancellationNote {get; set;}

       public DateTime DateCreated {get; set;}
       public string? FaultPhotoUrl{get; set;}

    /// <summary>
    /// Optimistic-concurrency token. Two people acting on the same job at once
    /// (accept vs. decline, complete vs. cancel) used to resolve as
    /// last-writer-wins; now the loser's save fails and is reported instead.
    /// </summary>
    public byte[] RowVersion {get; set;} = Array.Empty<byte>();
}
