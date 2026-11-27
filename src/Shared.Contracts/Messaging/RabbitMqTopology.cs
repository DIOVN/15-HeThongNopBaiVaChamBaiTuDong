namespace Shared.Contracts.Messaging;

/// <summary>
/// Định nghĩa tên Exchange, Queue và Routing Key dùng chung qua RabbitMQ.
/// </summary>
public static class RabbitMqTopology
{
    public const string GradingExchange = "detai15.grading.exchange";
    public const string DeadLetterExchange = "detai15.grading.dlx";

    public const string GradingRequestQueue = "detai15.grading.requests";
    public const string GradingCompletedQueue = "detai15.grading.completed";
    public const string DeadLetterQueue = "detai15.grading.dlq";

    public const string SubmissionSubmittedRoutingKey = "submission.submitted";
    public const string SubmissionGradedRoutingKey = "submission.graded";
}
