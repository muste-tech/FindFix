using FindFix.Models.ViewModels;

namespace FindFix.Services;

/// <summary>
/// Builds the tab menu shown inside each role's area. Keeping this in one place
/// means the technician, customer and admin pages stay in step, and adding a
/// page only needs a single entry here.
/// </summary>
public static class SectionMenu
{
    public static SectionMenuViewModel ForTechnician(string activeAction, int pendingJobs = 0)
    {
        return new SectionMenuViewModel
        {
            SectionLabel = "Technician",
            Items = new List<SectionMenuItem>
            {
                Item("Overview", "Jobs waiting, work in progress and your rating",
                    "/Technician", activeAction == "Index"),
                Item("Job requests", "Accept, start and complete jobs",
                    "/Technician/Requests", activeAction == "Requests",
                    pendingJobs > 0 ? pendingJobs : null),
                Item("My profile", "Services, area, experience and photo",
                    "/Technician/CompleteProfile", activeAction == "CompleteProfile"),
                Item("Reviews", "Your rating and what customers said",
                    "/Technician/Reviews", activeAction == "Reviews")
            }
        };
    }

    public static SectionMenuViewModel ForCustomer(string activeAction, int openRequests = 0)
    {
        return new SectionMenuViewModel
        {
            SectionLabel = "Customer",
            Items = new List<SectionMenuItem>
            {
                Item("Dashboard", "Find technicians and track your jobs",
                    "/Customer", activeAction == "Index"),
                Item("Search", "Browse by service and area",
                    "/Customer/Search", activeAction == "Search"),
                Item("My requests", "Jobs you have sent and their status",
                    "/Customer/MyRequests", activeAction == "MyRequests",
                    openRequests > 0 ? openRequests : null),
                Item("My profile", "Name, phone, area and photo",
                    "/Customer/EditProfile", activeAction == "EditProfile")
            }
        };
    }

    public static SectionMenuViewModel ForAdmin(string activeAction, int pendingVerifications = 0)
    {
        return new SectionMenuViewModel
        {
            SectionLabel = "Admin",
            Items = new List<SectionMenuItem>
            {
                Item("Overview", "Technicians and customers",
                    "/Admin", activeAction == "Index",
                    pendingVerifications > 0 ? pendingVerifications : null),
                Item("Services", "The service catalogue",
                    "/Admin/Services", activeAction == "Services"),
                Item("Areas", "States and areas around campus",
                    "/Admin/Locations", activeAction == "Locations")
            }
        };
    }

    private static SectionMenuItem Item(
        string label, string description, string url, bool isActive, int? count = null)
    {
        return new SectionMenuItem
        {
            Label = label,
            Description = description,
            Url = url,
            IsActive = isActive,
            Count = count
        };
    }
}
