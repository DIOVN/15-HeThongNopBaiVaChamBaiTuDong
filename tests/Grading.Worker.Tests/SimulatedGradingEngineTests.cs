using Grading.Worker.Grading;

namespace Grading.Worker.Tests;

public sealed class SimulatedGradingEngineTests
{
    private readonly SimulatedGradingEngine _engine = new();

    [Fact]
    public void Evaluate_WhenLengthAndAllKeywordsMatch_ReturnsFullScore()
    {
        var rule = "minLength:80;keywords:exchange,queue,routing key,ack";
        var content = "RabbitMQ sử dụng Exchange để nhận message và định tuyến qua Routing Key vào Queue. " +
                      "Worker xử lý xong mới gửi manual Ack để đảm bảo không mất dữ liệu.";

        var result = _engine.Evaluate(content, rule, 10.00m);

        Assert.Equal(10.00m, result.Score);
        Assert.Equal(4, result.MatchedKeywords);
        Assert.Equal(4, result.TotalKeywords);
        Assert.True(result.ContentLength >= 80);
        Assert.Contains("Xuất sắc", result.Feedback);
        Assert.Contains("Đạt", result.Feedback);
    }

    [Fact]
    public void Evaluate_WhenPartialKeywordsAndShortContent_ReturnsProportionalScoreAndListsMissing()
    {
        var rule = "minLength:100;keywords:worker,async,idempotency,retry";
        var content = "Worker chạy async để chấm bài."; // 30 chars, 2/4 keywords

        var result = _engine.Evaluate(content, rule, 10.00m);

        // 0.30 * (30/100) * 10 + 0.70 * (2/4) * 10 = 0.9 + 3.5 = 4.40
        Assert.Equal(4.40m, result.Score);
        Assert.Equal(2, result.MatchedKeywords);
        Assert.Equal(4, result.TotalKeywords);
        Assert.Contains("Còn thiếu: idempotency, retry", result.Feedback);
        Assert.Contains("Chưa đạt", result.Feedback);
    }

    [Fact]
    public void Evaluate_WhenContentIsEmpty_ReturnsZeroScore()
    {
        var rule = "minLength:60;keywords:signalr,hub,group,realtime";

        var result = _engine.Evaluate("   ", rule, 10.00m);

        Assert.Equal(0.00m, result.Score);
        Assert.Equal(0, result.MatchedKeywords);
        Assert.Contains("Cần bổ sung thêm nội dung", result.Feedback);
    }

    [Fact]
    public void Evaluate_IsDeterministicAcrossRepeatedCalls()
    {
        var rule = "minLength:60;keywords:signalr,hub,group,realtime";
        var content = "Sử dụng SignalR Hub để gửi thông báo realtime cho từng group sinh viên.";

        var first = _engine.Evaluate(content, rule, 10.00m);
        var second = _engine.Evaluate(content, rule, 10.00m);

        Assert.Equal(first.Score, second.Score);
        Assert.Equal(first.Feedback, second.Feedback);
    }
}
