using FindFix.Data;
using FindFix.Models;
using Microsoft.EntityFrameworkCore;

namespace FindFix.Services;

/// <summary>
/// Keeps FindFix focused on the FUTA campus.
/// The state list holds only FUTA, and its areas cover every gate, hostel, faculty,
/// landmark and surrounding lodge belt so nobody has to type their own location.
/// Runs on startup and is safe to run repeatedly: it only adds missing rows and
/// hides other states (nothing is deleted, so existing data can be restored).
/// </summary>
public static class LocationSeeder
{
    public const string FutaStateName = "FUTA Campus";

    // Every area is stored as a plain name because the profile pickers show one flat dropdown.
    private static readonly string[] FutaAreas =
    {
        // Gates
        "North Gate",
        "South Gate",
        "West Gate",
        "East Gate",
        "Main Gate",
        "Ilesha-Owo Expressway",

        // Main campus - Obanla
        "Obanla (Main Campus)",
        "Obanla Roundabout",
        "Obanla",
        "Senate Building",
        "SUB Building",
        "SUG Building",
        "ETF Building",
        "CCE Building",
        "University Library",
        "Great Hall",
        "Sports Complex",
        "FUTA Gym Centre",
        "Tennis Court",
        "New Health Centre",
        "Old Health Centre",
        "FUTA Printing Press",
        "FUTA Secondary School",
        "School of Postgraduate Studies (SPGS)",
        "Malu Road",
        "Works Department",
        "FUTA Staff Quarters",
        "FUTA Guest House",
        "FUTA Commercial Area",
        "FUTA Motor Park",
        "South Gate Check Post",
        "Electronic Test Centre (ETC)",

        // Schools (FUTA split the old School of Sciences into SPS and SLS in 2021)
        "School of Engineering & Engineering Technology (SEET)",
        "School of Physical Sciences (SPS)",
        "School of Life Sciences (SLS)",
        "School of Agriculture & Agricultural Technology (SAAT)",
        "School of Environmental Technology (SET)",
        "School of Earth & Mineral Sciences (SEMS)",
        "School of Computing (SOC)",
        "School of Logistics & Innovation Technology (SLIT)",
        "College of Health Sciences",
        "School of Basic Medical Sciences (SBMS)",
        "School of Clinical Sciences (SCS)",

        // Departments and workshops
        "Physics Department",
        "Chemistry Department",
        "Biochemistry Department",
        "Microbiology Department",
        "Mathematics & Statistics Department",
        "General Studies Unit (GNS)",
        "Computer Science Department",
        "Civil Engineering Department",
        "Electrical & Electronics Engineering Department",
        "Mechanical Engineering Workshop",
        "Agricultural Engineering Workshop",
        "Industrial Design Studio",
        "Animal Production Department",
        "Architecture Department",
        "Quantity Surveying Department",
        "Applied Geology Department",
        "Applied Geophysics Department",
        "Meteorology Department",

        // Hostels on campus
        "Akindeko Hall",
        "Abiola Hall",
        "Adeniyi Hall",
        "Adeboye Hall",
        "Jibowu Hall",
        "Jadesola Hall",
        "Awosika Hall",
        "Oba Adesida Hall",
        "Bisi Balogun Hall (PG)",
        "CMS Hall",
        "FUTASCOOP",

        // Worship centres around campus
        "RCF FUTA",
        "Alaba Layout",
        "Alaba Street",
        "DLCF FUTA",
        "Apostolic Faith Campus Fellowship",
        "City of David Parish (RCCG)",
        "Elroi Ministries (Alaba)",
        "CCF NIFES",
        "Solomon's Palace Parish (RCCG)",
        "FUTA Central Mosque",
        "Little Tokyo",

        // South gate and the lodge belt around it
        "Obakekere",
        "Ijoka",
        "Ijoka Road",
        "Aponmu",
        "Redemption Area",
        "Redemption Road",
        "Apatapiti",
        "Apatapiti Layout",
        "Ilesha Road",
        "Stateline Road",
        "StateLine",
        "FUTA South Gate Axis",
        "Bolorunduro",
        "Ilaje",
        "Ijapo Estate",

        // North gate side
        "704 Area",
        "Usman Dan Fodio Road",
        "Yobel Road",
        "FUTA North Gate Axis",
        "Oba-Ile",
        "Oba-Ile Road",
        "Airport Road",
        "Iju",
        "Ita-Ogbolu Road",

        // Aule
        "Aule",
        "Aule Road",
        "Aule Junction",

        // Akure city landmarks students use
        "Leo Junction",
        "Alagbaka",
        "Ijapo",
        "Oke-Aro",
        "Isikan",
        "Araromi",
        "Ayedun",
        "Oke-Ogba",
        "Oda Road",
        "Ondo Road",
        "Ita Oniyan",
        "Ijomu",
        "Oyemekun Road",
        "Oba Adesida Road",
        "Isolo",
        "Hospital Road",
        "NEPA",
        "Sijuwade",
        "Fanibi",
        "Arakale",
        "Oshinle",
        "Ijigbo",
        "Ilesa Garage",
        "Champion Junction",
        "Koseunti",
        "Bye-Pass",
        "Odofin",
        "St Peters",
        "Lafe",
        "Airways",
        "Igbatoro Road",
        "FUTA Road",
        "Embassy",
        "Wesco",
        "Roadblock",
        "Iya Abula"
    };

    // Older seeds used different spellings (an "Akure" prefix on the gates, the old
    // "School of Sciences" before FUTA split it into SPS and SLS). Those rows are kept
    // but hidden, and anything pointing at the old spelling moves to the current name.
    private static readonly Dictionary<string, string> LegacyAreaNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Akure North gate"] = "North Gate",
        ["Akure South gate"] = "South Gate",
        ["Akure West gate"] = "West Gate",
        ["School of Engineering (SEET)"] = "School of Engineering & Engineering Technology (SEET)",
        ["School of Sciences (SOS)"] = "School of Physical Sciences (SPS)",
        ["School of Agriculture (SAAT)"] = "School of Agriculture & Agricultural Technology (SAAT)",
        ["School of Earth and Mineral Sciences (SEMS)"] = "School of Earth & Mineral Sciences (SEMS)",
        ["School of Computing"] = "School of Computing (SOC)",
        ["Postgraduate School"] = "School of Postgraduate Studies (SPGS)"
    };

    public static async Task ApplyAsync(AppDbContext context, ILogger logger)
    {
        var futa = await context.Locations
            .FirstOrDefaultAsync(l => l.Name == FutaStateName);

        if (futa == null)
        {
            futa = new Location { Name = FutaStateName, isActive = true };
            context.Locations.Add(futa);
            try
            {
                await context.SaveChangesAsync();
                logger.LogInformation("Created the {State} state.", FutaStateName);
            }
            catch (DbUpdateException ex) when (RatingService.IsUniqueViolation(ex))
            {
                // Another instance created it at the same moment — reload theirs.
                context.Entry(futa).State = EntityState.Detached;
                futa = await context.Locations.FirstAsync(l => l.Name == FutaStateName);
            }
        }
        else if (!futa.isActive)
        {
            futa.isActive = true;
        }

        // Hide every other state so the pickers only show FUTA (rows are kept, not deleted)
        var otherStates = await context.Locations
            .Where(l => l.Id != futa.Id && l.isActive)
            .ToListAsync();
        foreach (var state in otherStates)
        {
            state.isActive = false;
            logger.LogInformation("Hid state {State} (FUTA-only mode).", state.Name);
        }
        await context.SaveChangesAsync();

        var otherAreas = await context.LocationAreas
            .Where(a => a.LocationId != futa.Id && a.isActive)
            .ToListAsync();
        foreach (var area in otherAreas)
        {
            area.isActive = false;
        }
        await context.SaveChangesAsync();

        // Add any missing FUTA areas and revive ones that exist but were hidden
        var existing = await context.LocationAreas
            .Where(a => a.LocationId == futa.Id)
            .ToDictionaryAsync(a => a.Name, StringComparer.OrdinalIgnoreCase);

        var added = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in FutaAreas)
        {
            // Guard against a name being listed twice in the array above
            if (!seen.Add(name))
            {
                continue;
            }

            if (existing.TryGetValue(name, out var area))
            {
                if (!area.isActive)
                {
                    area.isActive = true;
                }
                continue;
            }

            context.LocationAreas.Add(new LocationArea
            {
                Name = name,
                LocationId = futa.Id,
                isActive = true
            });
            added++;
        }

        await context.SaveChangesAsync();
        if (added > 0)
        {
            logger.LogInformation("Added {Count} FUTA areas.", added);
        }

        // Fold the old spellings into the current names, then hide the old rows.
        // This runs on every start but only writes when an old row is still visible.
        var legacyNames = LegacyAreaNames.Keys.ToList();
        var legacyRows = await context.LocationAreas
            .Where(a => a.LocationId == futa.Id && a.isActive)
            .Where(a => legacyNames.Contains(a.Name))
            .ToListAsync();

        foreach (var legacy in legacyRows)
        {
            var canonical = LegacyAreaNames[legacy.Name];

            var customers = await context.Customers
                .Where(c => c.Location == legacy.Name)
                .ToListAsync();
            foreach (var customer in customers)
            {
                customer.Location = canonical;
            }

            var technicians = await context.Technicians
                .Where(t => t.Location == legacy.Name)
                .ToListAsync();
            foreach (var technician in technicians)
            {
                technician.Location = canonical;
            }

            var jobs = await context.JobRequests
                .Where(j => j.Location == legacy.Name)
                .ToListAsync();
            foreach (var job in jobs)
            {
                job.Location = canonical;
            }

            legacy.isActive = false;
            logger.LogInformation("Renamed {Old} to {New} and hid the old area.", legacy.Name, canonical);
        }

        await context.SaveChangesAsync();
    }
}
