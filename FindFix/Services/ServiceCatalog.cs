namespace FindFix.Services;

/// <summary>
/// The catalogue of services technicians can offer. Kept in one place so the
/// seeder, the search page and the technician profile all use the same list.
/// </summary>
public static class ServiceCatalog
{
    /// <summary>
    /// Category => the services inside it. The order here is the order shown in
    /// dropdowns, so the common trades sit near the top.
    /// </summary>
    public static readonly (string Category, string[] Services)[] Groups =
    {
        ("Home & repairs", new[]
        {
            "Plumbing",
            "Pipe & Leak Repair",
            "Water Tank Installation",
            "Borehole & Pump Repair",
            "Electrical",
            "Wiring & Rewiring",
            "Generator Repair",
            "Solar & Inverter Installation",
            "Air Conditioner Installation",
            "Air Conditioner Repair",
            "Refrigerator Repair",
            "Washing Machine Repair",
            "Electronics Repair",
            "Phone & Tablet Repair",
            "Laptop & Computer Repair",
            "TV & Satellite Installation",
            "Carpentry",
            "Furniture Making & Repair",
            "Door & Lock Installation",
            "Cabinet & Wardrobe Fitting",
            "Painting",
            "Tiling & Flooring",
            "POP & Ceiling Work",
            "Bricklaying & Masonry",
            "Welding & Metalwork",
            "Aluminium & Glass Work",
            "Roofing",
            "Curtain & Blind Installation"
        }),
        ("Cleaning & surroundings", new[]
        {
            "Cleaning Services",
            "Deep Cleaning",
            "Laundry & Ironing",
            "Fumigation & Pest Control",
            "Waste Removal",
            "Gardening & Landscaping",
            "Interior Decoration"
        }),
        ("Beauty & personal care", new[]
        {
            "Hair Styling & Barbering",
            "Braiding & Weaving",
            "Makeup & Beauty",
            "Nail Care",
            "Tailoring & Fashion Design",
            "Shoe Maker & Cobbler",
            "Bag & Leather Repair",
            "Jewellery Repair"
        }),
        ("Food & events", new[]
        {
            "Catering & Cooking",
            "Baking & Pastries",
            "Event Planning",
            "Photography & Videography",
            "DJ & Sound Setup",
            "Cake Decoration",
            "Drinks & Bar Service"
        }),
        ("Transport & errands", new[]
        {
            "Car Repair & Mechanic",
            "Car Wash & Detailing",
            "Motorcycle Repair",
            "Bicycle Repair",
            "Driver & Delivery",
            "Dispatch Rider",
            "Moving & Relocation",
            "Errand Running",
            "Truck & Van Hire"
        }),
        ("Academic & digital", new[]
        {
            "Tutoring & Lessons",
            "Assignment & Project Help",
            "Graphic Design",
            "Web & App Development",
            "Data Analysis",
            "Printing & Binding",
            "CV & Document Writing",
            "Social Media Management",
            "Video Editing"
        }),
        ("Health & fitness", new[]
        {
            "Fitness Training",
            "Massage & Therapy",
            "Physiotherapy",
            "Nursing & Caregiving",
            "First Aid Training"
        }),
        ("Other", new[]
        {
            "Security Services",
            "CCTV Installation",
            "Home Automation",
            "Sign Writing",
            "Upholstery",
            "Poultry & Farming Help",
            "General Handyman"
        })
    };

    /// <summary>Every service, paired with the category it belongs to.</summary>
    public static IEnumerable<(string Name, string Category)> Entries =>
        Groups.SelectMany(g => g.Services.Select(s => (Name: s, Category: g.Category)));
}
