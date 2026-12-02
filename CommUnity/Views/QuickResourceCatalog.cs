namespace CommUnity.Views;

public sealed record QuickResource(
    string Name,
    string Category,
    string Description,
    string? Contact = null,
    string? Website = null,
    string WebsiteLabel = "Open website")
{
    public bool HasContact => !string.IsNullOrWhiteSpace(Contact);
    public bool HasWebsite => !string.IsNullOrWhiteSpace(Website);
}

public sealed class QuickResourceGroup(string name, IEnumerable<QuickResource> resources)
    : List<QuickResource>(resources)
{
    public string Name { get; } = name;
}

internal static class QuickResourceCatalog
{
    private static IReadOnlyList<QuickResource> Entries { get; } =
    [
        new("Emergency services", "Emergency & safety",
            "Call for Police, Fire or Ambulance in an emergency.", "111"),
        new("National Poisons Centre", "Emergency & safety",
            "Free 24/7 advice for suspected poisoning. If the person is unconscious or having trouble breathing, call 111.",
            "0800 764 766 (0800 POISON)"),
        new("Police non-emergency", "Emergency & safety",
            "Report an incident such as theft or property damage when there is no immediate danger.", "105",
            "https://www.police.govt.nz/use-105", "Report to Police online"),
        new("Urgent road incidents", "Emergency & safety",
            "Call from a mobile for urgent road hazards or non-injury crashes. Call 111 if life is at risk.", "*555",
            "https://www.police.govt.nz/advice/driving-and-road-safety/report-road-incident-unsafe-driver",
            "When to use *555"),
        new("Auckland Emergency Management", "Emergency & safety",
            "Check Civil Defence alerts and find advice on preparing for emergencies.",
            Website: "https://www.aucklandemergencymanagement.govt.nz/",
            WebsiteLabel: "View alerts and advice"),
        new("Healthline", "Health & wellbeing",
            "Free health advice from nurses and paramedics, 24/7.", "0800 611 116"),
        new("1737 Need to talk?", "Health & wellbeing",
            "Free, confidential mental health and emotional support, 24/7. If anyone is in immediate danger, call 111.",
            "Call or text 1737"),
        new("Starship Children's Emergency Department", "Children & babies",
            "Children's emergency care at 2 Park Road, Grafton, Auckland. For an ambulance, call 111.",
            "09 307 4902", "https://starship.org.nz/directory-of-services/children%E2%80%99s-emergency-department/",
            "View hospital details"),
        new("PlunketLine", "Children & babies",
            "Free 24/7 advice from a nurse on feeding, sleep and health for babies and children aged 0–5.",
            "0800 933 922", "https://www.plunket.org.nz/plunket-and-you/services-we-offer/plunketline/",
            "Get parenting support"),
        new("Baby and child choking", "Children & babies",
            "Hato Hone St John first-aid guide. Call 111 if a child or baby cannot breathe.",
            Website: "https://www.stjohn.org.nz/First-Aid/First-Aid-Library/Choking",
            WebsiteLabel: "Read choking first aid"),
        new("Baby CPR", "Children & babies",
            "Hato Hone St John guide to infant CPR. Call 111 if a baby is unresponsive and not breathing normally.",
            Website: "https://www.stjohn.org.nz/first-aid/first-aid-library/resuscitation/baby-cpr/",
            WebsiteLabel: "Read baby CPR guidance"),
        new("Auckland Council Animal Management", "Animals & pets",
            "Report roaming or dangerous dogs and dog attacks in Auckland.", "0800 462 685",
            "https://ourauckland.aucklandcouncil.govt.nz/news/2024/05/preventing-dog-bites/", "See dog safety and reporting advice"),
        new("SPCA Auckland", "Animals & pets",
            "Help for sick or injured found animals and animal welfare concerns.", "09 256 7300",
            "https://www.spca.nz/centre/auckland-centre/found-lost-animals", "Get animal rescue advice"),
        new("Animal Emergency Auckland", "Animals & pets",
            "Emergency vet care in Mount Wellington and after-hours care in Henderson. Call ahead.", "09 849 2121",
            "https://animalemergency.co.nz/contact/", "See clinics and hours"),
        new("ARC Vets Central", "Animals & pets",
            "24-hour emergency vet in Freemans Bay. The website also lists the North Shore clinic.", "09 281 5815",
            "https://arcvets.co.nz/contact/", "See ARC clinics"),
        new("DOC wildlife hotline", "Animals & pets",
            "Report sick or injured native wildlife or stranded whales and dolphins.", "0800 362 468",
            "https://www.doc.govt.nz/nature/native-animals/sick-injured-and-dead-wildlife/", "Get wildlife help"),
        new("Mr Plumber", "Trades & repairs",
            "Auckland plumbing, drain unblocking and gasfitting, with a 24/7 emergency service.", "0800 677 586",
            "https://www.mrplumber.nz/contact-us/", "Contact Mr Plumber"),
        new("Ross's Plumbing", "Trades & repairs",
            "Emergency and general plumbing, drainage and gasfitting in South Auckland.", "0800 363 747",
            "https://rosssplumbing.co.nz/", "Contact Ross's Plumbing"),
        new("Laser Electrical Auckland Central", "Trades & repairs",
            "Electricians for home wiring, fault-finding and electrical repairs.", "09 638 8883",
            "https://www.lasergroup.co.nz/m/laser-electrical-auckland-central", "Contact Laser Electrical"),
        new("Auckland Builders & Renovations", "Trades & repairs",
            "Auckland builders for home renovations and building projects.", "09 274 5720",
            "https://buildersrenovations.co.nz/contact/", "Contact the builders"),
        new("Auckland flooding", "Flooding & storms",
            "Report flooding to Auckland Council. Call 111 if anyone is in immediate danger.", "09 301 0101",
            "https://www.aucklandemergencymanagement.govt.nz/floods", "Read flood advice"),
        new("Watercare faults", "Flooding & storms",
            "Report public water leaks or wastewater overflows in Auckland. Call and press 1.", "09 442 2222",
            "https://www.watercare.co.nz/home/faults-and-outages/when-to-report-a-fault", "Report a water fault"),
        new("MetService weather warnings", "Flooding & storms",
            "Check current severe weather watches and warnings before travelling.",
            Website: "https://www.metservice.com/warnings/home", WebsiteLabel: "Check weather warnings"),
        new("Cleaning up after a flood", "Flooding & storms",
            "HealthEd guidance on floodwater, contaminated food and cleaning up safely.",
            Website: "https://healthed.govt.nz/products/cleaning-up-a-flooded-home-he2949",
            WebsiteLabel: "Read flood cleanup guidance"),
        new("Fire and Emergency New Zealand", "Fire safety",
            "If there is a fire, get out, stay out and call 111 when safe.", "111",
            "https://www.fireandemergency.nz/home-fire-safety/in-the-event-of-a-fire/what-to-do-in-a-house-fire/",
            "What to do in a house fire"),
        new("Home fire safety", "Fire safety",
            "Plan how to get out, check your smoke alarms or book a home fire safety visit.",
            Website: "https://www.fireandemergency.nz/home-fire-safety/sort-your-home-fire-safety/",
            WebsiteLabel: "Plan and prepare"),
        new("Surf Life Saving New Zealand", "Beach & water safety",
            "Learn to spot rip currents. If caught in a rip, float and raise a hand for help.",
            Website: "https://www.surflifesaving.org.nz/stay-safe/beach-hazards/rips",
            WebsiteLabel: "Read rip current advice"),
        new("Safeswim", "Beach & water safety",
            "Check beach conditions, water quality and where to find lifeguards.",
            Website: "https://safeswim.org.nz/", WebsiteLabel: "Check beaches"),
        new("Natural Hazards Commission", "Insurance & claims",
            "Learn about natural hazards cover and who to contact about a claim. For most claims, start with your insurer.",
            "0800 326 243", "https://www.naturalhazards.govt.nz/contact-us/", "Get claims guidance"),
        new("Insurance & Financial Services Ombudsman", "Insurance & claims",
            "Get free, independent help with a complaint about a participating insurer.", "0800 888 202",
            "https://www.consumerprotection.govt.nz/help-product-service/managing-money/how-to-complain-about-your-financial-service-provider",
            "Get insurance complaint guidance"),
        new("New Zealand Claims Resolution Service", "Insurance & claims",
            "Advice for homeowners with residential insurance claims after a natural disaster.", "0508 624 327",
            "https://www.nzcrs.govt.nz/", "Get claims support"),
        new("Auckland Transport", "Local & community services",
            "Find bus, train and ferry timetables, maps and service updates.", "09 366 6400",
            "https://at.govt.nz/bus-train-ferry", "Check Auckland public transport"),
        new("NZTA state highway line", "Local & community services",
            "Get 24/7 state highway travel information or report a hazard affecting travel.", "0800 44 44 49",
            "https://www.journeys.nzta.govt.nz/highway-conditions", "Check state highway conditions"),
        new("Auckland Council", "Local & community services",
            "Ask about local services or report an issue.", "09 301 0101",
            "https://new.aucklandcouncil.govt.nz/en/report-problem.html", "Contact Auckland Council"),
        new("Citizens Advice Bureau", "Local & community services",
            "Find free, confidential advice on topics like housing, work and government services.",
            Website: "https://www.cab.org.nz/find-a-cab",
            WebsiteLabel: "Find a local CAB"),
    ];

    internal static IReadOnlyList<QuickResourceGroup> Search(string? query)
    {
        var terms = (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return Entries.Where(resource => terms.All(term =>
            resource.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Contact?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            resource.Contact?.Replace(" ", "").Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            (resource.HasWebsite && resource.WebsiteLabel.Contains(term, StringComparison.OrdinalIgnoreCase))))
            .GroupBy(resource => resource.Category)
            .Select(group => new QuickResourceGroup(group.Key, group))
            .ToArray();
    }
}
