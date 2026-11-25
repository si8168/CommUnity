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

internal static class QuickResourceCatalog
{
    internal static IReadOnlyList<QuickResource> Entries { get; } =
    [
        new("Emergency services", "Emergency",
            "Call for Police, Fire or Ambulance in an emergency.", "111"),
        new("Healthline", "Health advice",
            "Free health advice from nurses and paramedics, 24/7.", "0800 611 116"),
        new("1737 Need to talk?", "Mental health support",
            "Free, confidential emotional support, 24/7. If anyone is in immediate danger, call 111.",
            "Call or text 1737"),
        new("National Poisons Centre", "Poisoning",
            "Free 24/7 advice for suspected poisoning. If the person is unconscious or having trouble breathing, call 111.",
            "0800 764 766 (0800 POISON)"),
        new("Auckland Transport", "Public transport",
            "Check bus, train and ferry changes, closures and severe-weather travel advice.",
            Website: "https://at.govt.nz/bus-train-ferry/service-announcements",
            WebsiteLabel: "Check service updates"),
        new("Auckland Council", "Council services",
            "Ask about local services or report an issue.", "09 301 0101",
            "https://www.aucklandcouncil.govt.nz/en/report-problem/email-us.html", "Make an enquiry"),
        new("Auckland Emergency Management", "Civil Defence",
            "Check local alerts and find advice on preparing for emergencies.",
            Website: "https://www.aucklandemergencymanagement.govt.nz/",
            WebsiteLabel: "View alerts and advice"),
        new("AT network maps and timetables", "Public transport",
            "Find Auckland bus, train and ferry maps, timetables and travel guides.",
            Website: "https://at.govt.nz/timetables",
            WebsiteLabel: "Find maps and timetables"),
        new("Citizens Advice Bureau", "Community support",
            "Find free, confidential advice on topics like housing, work and government services.",
            Website: "https://www.cab.org.nz/find-a-cab",
            WebsiteLabel: "Find a local CAB"),
    ];

    internal static IReadOnlyList<QuickResource> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Entries;

        var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return Entries.Where(resource => terms.All(term =>
            resource.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Category.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            resource.Contact?.Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            resource.Contact?.Replace(" ", "").Contains(term, StringComparison.OrdinalIgnoreCase) == true ||
            (resource.HasWebsite && resource.WebsiteLabel.Contains(term, StringComparison.OrdinalIgnoreCase))))
            .ToArray();
    }
}
