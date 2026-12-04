namespace Grading.Worker.Grading;

public sealed record GradingResult(
    decimal Score,
    string Feedback,
    int MatchedKeywords,
    int TotalKeywords,
    int ContentLength,
    int RequiredLength);

public interface IGradingEngine
{
    GradingResult Evaluate(string content, string gradingRule, decimal maxScore);
}

/// <summary>
/// Bộ chấm bài tự động giả lập theo quy tắc tất định (minLength và keywords) từ Assignment.GradingRule.
/// </summary>
public sealed class SimulatedGradingEngine : IGradingEngine
{
    public GradingResult Evaluate(string content, string gradingRule, decimal maxScore)
    {
        var normalizedContent = (content ?? string.Empty).Trim();
        var (requiredLength, keywords) = ParseRule(gradingRule);
        var effectiveMaxScore = maxScore > 0m ? maxScore : 10m;

        var contentLength = normalizedContent.Length;
        var lengthRatio = requiredLength <= 0
            ? (contentLength > 0 ? 1m : 0m)
            : Math.Min(1m, contentLength / (decimal)requiredLength);

        var matched = new List<string>();
        var missing = new List<string>();

        foreach (var keyword in keywords)
        {
            if (normalizedContent.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                matched.Add(keyword);
            }
            else
            {
                missing.Add(keyword);
            }
        }

        var keywordRatio = keywords.Count == 0
            ? 1m
            : matched.Count / (decimal)keywords.Count;

        var totalRatio = (requiredLength, keywords.Count) switch
        {
            ( > 0, > 0) => (0.30m * lengthRatio) + (0.70m * keywordRatio),
            ( > 0, 0) => lengthRatio,
            ( <= 0, > 0) => keywordRatio,
            _ => contentLength > 0 ? 1m : 0m
        };

        var score = Math.Round(
            Math.Clamp(totalRatio * effectiveMaxScore, 0m, effectiveMaxScore),
            2,
            MidpointRounding.AwayFromZero);

        var feedback = BuildFeedback(
            score,
            effectiveMaxScore,
            contentLength,
            requiredLength,
            matched,
            missing);

        return new GradingResult(
            score,
            feedback,
            matched.Count,
            keywords.Count,
            contentLength,
            requiredLength);
    }

    private static (int RequiredLength, List<string> Keywords) ParseRule(string gradingRule)
    {
        var requiredLength = 0;
        var keywords = new List<string>();

        if (string.IsNullOrWhiteSpace(gradingRule))
        {
            return (requiredLength, keywords);
        }

        var segments = gradingRule.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var segment in segments)
        {
            var separatorIndex = segment.IndexOf(':');
            if (separatorIndex <= 0)
            {
                continue;
            }

            var key = segment[..separatorIndex].Trim();
            var value = segment[(separatorIndex + 1)..].Trim();

            if (key.Equals("minLength", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(value, out var parsedLength)
                && parsedLength >= 0)
            {
                requiredLength = parsedLength;
            }
            else if (key.Equals("keywords", StringComparison.OrdinalIgnoreCase))
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var kw in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (seen.Add(kw))
                    {
                        keywords.Add(kw);
                    }
                }
            }
        }

        return (requiredLength, keywords);
    }

    private static string BuildFeedback(
        decimal score,
        decimal maxScore,
        int contentLength,
        int requiredLength,
        List<string> matched,
        List<string> missing)
    {
        var ratio = maxScore > 0m ? score / maxScore : 0m;
        var rating = ratio switch
        {
            >= 0.85m => "Xuất sắc",
            >= 0.65m => "Khá tốt",
            >= 0.50m => "Đạt yêu cầu",
            _ => "Cần bổ sung thêm nội dung"
        };

        var parts = new List<string> { $"Đánh giá: {rating} ({score:0.##}/{maxScore:0.##} điểm)." };

        if (requiredLength > 0)
        {
            var lengthStatus = contentLength >= requiredLength ? "Đạt" : "Chưa đạt";
            parts.Add($"Độ dài: {contentLength}/{requiredLength} ký tự ({lengthStatus}).");
        }

        var totalKeywords = matched.Count + missing.Count;
        if (totalKeywords > 0)
        {
            var keywordSummary = $"Từ khóa: {matched.Count}/{totalKeywords}";
            if (matched.Count > 0)
            {
                keywordSummary += $" [Đã có: {string.Join(", ", matched)}]";
            }

            if (missing.Count > 0)
            {
                keywordSummary += $" [Còn thiếu: {string.Join(", ", missing)}]";
            }

            parts.Add(keywordSummary + ".");
        }

        return string.Join(" ", parts);
    }
}
