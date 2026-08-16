using System;
using System.Collections.Generic;

namespace CodexEngine.Learning;

public enum FeedbackType
{
    FalsePositive,
    CorrectFinding,
    MissingFinding,
    StylePreference
}

public record UserFeedback(
    string FilePath,
    string TargetId,
    FeedbackType Type,
    string Comment,
    DateTime RecordedAt
);

public static class ActiveLearner
{
    private static readonly List<UserFeedback> _feedback = new();
    private static readonly object _lock = new();

    public static void RecordFeedback(UserFeedback feedback)
    {
        lock (_lock)
        {
            _feedback.Add(feedback);
        }
    }

    public static IReadOnlyList<UserFeedback> GetRecentFeedback(int count = 10)
    {
        lock (_lock)
        {
            return _feedback.Count > count
                ? _feedback[^count..].AsReadOnly()
                : _feedback.AsReadOnly();
        }
    }

    public static double GetAccuracy(string targetId)
    {
        lock (_lock)
        {
            int total = 0, correct = 0;
            foreach (var f in _feedback)
            {
                if (f.TargetId == targetId)
                {
                    total++;
                    if (f.Type == FeedbackType.CorrectFinding) correct++;
                }
            }
            return total > 0 ? (double)correct / total : 0.0;
        }
    }

    public static int TotalFeedback { get { lock (_lock) { return _feedback.Count; } } }
}
