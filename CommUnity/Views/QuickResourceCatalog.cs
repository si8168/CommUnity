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
        new("Auckland Emergency Management", "Emergency & safety",
            "Check Civil Defence alerts and find advice on preparing for emergencies.",
            Website: "https://www.aucklandemergencymanagement.govt.nz/",
            WebsiteLabel: "View alerts and advice"),
        new("Healthline", "Health & wellbeing",
            "Free health advice from nurses and paramedics, 24/7.", "0800 611 116"),
        new("1737 Need to talk?", "Health & wellbeing",
            "Free, confidential mental health and emotional support, 24/7. If anyone is in immediate danger, call 111.",
            "Call or text 1737"),
        new("Licensed builders", "Trades & repairs",
            "Find a licensed building contractor in your area or check their licence.",
            Website: "https://www.lbp.govt.nz/for-homeowners/find-an-lbp/",
            WebsiteLabel: "Find a licensed builder"),
        new("Plumbers, gasfitters and drainlayers", "Trades & repairs",
            "Find a tradesperson near you and check their licence and contact details.",
            Website: "https://www.pgdb.co.nz/advice_for_consumers/search_the_register/",
            WebsiteLabel: "Search the plumbing register"),
        new("Electrical Workers Registration Board", "Trades & repairs",
            "Check an electrician's licence or call the board for licensing enquiries.", "0800 661 000",
            "https://www.ewrb.govt.nz/for-consumers/about-licences/", "Check an electrical licence"),
        new("Natural Hazards Commission", "Insurance & claims",
            "Learn about natural hazards cover and who to contact about a claim. For most claims, start with your insurer.",
            "0800 326 243", "https://www.naturalhazards.govt.nz/contact-us/", "Get claims guidance"),
        new("Insurance & Financial Services Ombudsman", "Insurance & claims",
            "Get free, independent help with a complaint about a participating insurer.", "0800 888 202",
            "https://www.ifso.nz/complaints", "Get help with a complaint"),
        new("Auckland Transport", "Local & community services",
            "Check public transport changes, closures and severe-weather travel advice for buses, trains and ferries.",
            Website: "https://at.govt.nz/bus-train-ferry/service-announcements",
            WebsiteLabel: "Check service updates"),
        new("Auckland Council", "Local & community services",
            "Ask about local services or report an issue.", "09 301 0101",
            "https://www.aucklandcouncil.govt.nz/en/report-problem/email-us.html", "Make an enquiry"),
        new("AT network maps and timetables", "Local & community services",
            "Find Auckland public transport maps, timetables and travel guides for buses, trains and ferries.",
            Website: "https://at.govt.nz/timetables",
            WebsiteLabel: "Find maps and timetables"),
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
