namespace AlRabee.Domain.Notifications;

public static class NotificationPolicy
{
    public const int MaximumAttempts = 5;
    public static TimeSpan RetryDelay(int attempts) => TimeSpan.FromSeconds(30 * (1 << Math.Clamp(attempts - 1, 0, 4)));
    public static string? Message(string type) => type switch
    {
        "Application.Submitted" => "تم استلام طلب التوظيف.",
        "Application.Review" => "طلب التوظيف قيد المراجعة.",
        "Application.Interview" => "انتقل طلب التوظيف إلى مرحلة المقابلة.",
        "Application.Accepted" => "تم قبول طلب التوظيف.",
        "Application.Rejected" => "تم رفض طلب التوظيف.",
        "Application.Withdrawn" => "تم سحب طلب التوظيف.",
        _ => null
    };
}
