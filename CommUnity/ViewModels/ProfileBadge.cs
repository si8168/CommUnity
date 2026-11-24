namespace CommUnity.ViewModels;

internal sealed record ProfileBadge(string Title, string IconName, int Level, int Count, long Target)
{
    public double IconOpacity => Count > 0 ? 1 : 0.45;
    public string IconSource
    {
        get
        {
            var rim = Level switch
            {
                0 or 1 => "bronze",
                2 => "silver",
                3 => "gold",
                _ => "teal"
            };
            return $"badge_{IconName}_{rim}.png";
        }
    }

    public string LevelText => $"Level {Level}";
    public string ProgressText => $"{Count}/{Target}";
    public double ProgressFraction => (double)Count / Target;

    public static ProfileBadge FromCount(string title, string iconName, int count, ReadOnlySpan<int> milestones)
    {
        for (var level = 0; level < milestones.Length; level++)
        {
            if (count < milestones[level])
                return new ProfileBadge(title, iconName, level, count, milestones[level]);
        }

        // After the configured milestones, keep leveling up at multiples of the highest target.
        var step = milestones[^1];
        var completedSteps = count / step;
        var currentLevel = milestones.Length + completedSteps - 1;
        var nextTarget = (completedSteps + 1L) * step;
        return new ProfileBadge(title, iconName, currentLevel, count, nextTarget);
    }
}
