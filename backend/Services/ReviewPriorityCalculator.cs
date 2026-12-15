using ExamSphere.Api.Models;

namespace ExamSphere.Api.Services;

public sealed record ReviewPriorityResult(
    int Score,
    string Label,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Deterministic, documented review-priority calculator for browser and camera monitoring signals.
/// Produces review priority labels only — never an automatic cheating verdict or penalty.
/// </summary>
public static class ReviewPriorityCalculator
{
    public const string LowPriorityLabel = "Low review priority";
    public const string NeedsReviewLabel = "Needs review";
    public const string HighPriorityLabel = "High review priority";

    public static readonly IReadOnlyDictionary<ActivityEventType, int> EventWeights =
        new Dictionary<ActivityEventType, int>
        {
            [ActivityEventType.TabHidden] = 3,
            [ActivityEventType.WindowBlur] = 2,
            [ActivityEventType.WindowFocus] = 0,
            [ActivityEventType.FullscreenExit] = 3,
            [ActivityEventType.CopyAttempt] = 3,
            [ActivityEventType.PasteAttempt] = 4,
            [ActivityEventType.ContextMenu] = 1,
            [ActivityEventType.CameraPermissionDenied] = 4,
            [ActivityEventType.CameraUnavailable] = 2,
            [ActivityEventType.FaceAbsent] = 4,
            [ActivityEventType.MultipleFaces] = 6
        };

    public static ReviewPriorityResult Calculate(IEnumerable<ExamActivityLog> logs)
    {
        // Dismissed events are excluded so examiners can clear false positives.
        var activeLogs = logs
            .Where(l => l.ReviewStatus != ActivityReviewStatus.Dismissed)
            .ToList();

        if (activeLogs.Count == 0)
        {
            return new ReviewPriorityResult(0, LowPriorityLabel, new[] { "No un-dismissed monitoring signals." });
        }

        var score = 0;
        var reasons = new List<string>();
        var distinctSignalTypes = new HashSet<ActivityEventType>();

        foreach (var group in activeLogs.GroupBy(l => l.EventType))
        {
            var weight = EventWeights.TryGetValue(group.Key, out var w) ? w : 1;
            var count = group.Count();
            if (weight > 0)
            {
                distinctSignalTypes.Add(group.Key);
            }

            var groupScore = weight * count;

            if (group.Key == ActivityEventType.FaceAbsent)
            {
                var durationBonus = group.Sum(e =>
                    e.DurationSeconds.HasValue && e.DurationSeconds.Value > 0
                        ? Math.Min(4, e.DurationSeconds.Value / 15)
                        : 0);
                groupScore += durationBonus;
            }

            score += groupScore;

            if (groupScore > 0)
            {
                reasons.Add($"{group.Key}: {count} event(s) (weight {groupScore})");
            }
        }

        if (distinctSignalTypes.Count >= 3)
        {
            score += 4;
            reasons.Add($"Multiple independent signal types observed ({distinctSignalTypes.Count}, +4)");
        }

        // Single isolated event is never escalated above Low review priority.
        var nonZeroSignalCount = activeLogs.Count(l => EventWeights.TryGetValue(l.EventType, out var w) && w > 0);
        if (nonZeroSignalCount <= 1)
        {
            var capped = Math.Min(score, 7);
            if (nonZeroSignalCount == 1)
            {
                reasons.Add("Single isolated signal kept at Low review priority.");
            }
            return new ReviewPriorityResult(capped, LowPriorityLabel, reasons);
        }

        var label = score >= 18
            ? HighPriorityLabel
            : score >= 8
                ? NeedsReviewLabel
                : LowPriorityLabel;

        return new ReviewPriorityResult(score, label, reasons);
    }
}
