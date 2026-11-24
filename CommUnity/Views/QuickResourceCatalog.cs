namespace CommUnity.Views;

public sealed record QuickResource(string Name, string Description, string Contact, string? Website = null)
{
    public bool HasWebsite => !string.IsNullOrWhiteSpace(Website);
}

internal static class QuickResourceCatalog
{
    internal static IReadOnlyList<QuickResource> Entries { get; } =
    [
        new(
            "Emergency services",
            "Call for Police, Fire or Ambulance in an emergency.",
            "111"),
        new(
            "Healthline",
            "Free health advice from nurses and paramedics, 24/7.",
            "0800 611 116"),
        new(
            "Mental health support \u2014 1737 Need to talk?",
            "Free, confidential emotional support, 24/7. If anyone is in immediate danger, call 111.",
            "Call or text 1737"),
        new(
            "National Poisons Centre",
            "Free 24/7 advice for suspected poisoning. If the person is unconscious or having trouble breathing, call 111.",
            "0800 764 766 (0800 POISON)"),
        new(
            "Auckland Transport",
            "Check bus, train and ferry service changes, planned closures and severe-weather travel advice.",
            "https://at.govt.nz/bus-train-ferry/service-announcements"),
        new(
            "Auckland Council",
            "Contact the council about local services or issues.",
            "09 301 0101",
            "https://www.aucklandcouncil.govt.nz/en/report-problem/email-us.html"),
        new(
            "Civil Defence \u2014 Auckland Emergency Management",
            "Check local alerts and find advice on preparing for emergencies.",
            "https://www.aucklandemergencymanagement.govt.nz/"),
    ];
}
