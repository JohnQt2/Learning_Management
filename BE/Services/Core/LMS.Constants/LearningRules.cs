namespace LMS.Constants;

/// <summary>Quy tắc nghiệp vụ dùng chung giữa QuizModule và ResultModule.</summary>
public static class LearningRules
{
    /// <summary>Topic được coi là yếu khi tỷ lệ trả lời đúng nhỏ hơn ngưỡng này (60%).</summary>
    public const double WeakTopicThreshold = 0.60;

    /// <summary>Số học liệu tối đa được gợi ý cho mỗi Topic yếu.</summary>
    public const int MaxRecommendationsPerTopic = 2;

    /// <summary>Thang điểm của một lần làm bài.</summary>
    public const decimal MaxScore = 10m;

    /// <summary>Thời gian bù trễ mạng (giây) khi nộp Quiz có giới hạn thời gian hoặc sát giờ đóng.</summary>
    public const int QuizSubmitGraceSeconds = 60;

    /// <summary>Số lượt làm tối đa giảng viên được cấu hình cho một Quiz.</summary>
    public const int MaxQuizAttempts = 10;

    /// <summary>Giới hạn thời gian làm Quiz tối đa (phút).</summary>
    public const int MaxQuizTimeLimitMinutes = 600;

    /// <summary>Số tệp tối đa giảng viên cho phép trong một bài nộp.</summary>
    public const int MaxSubmissionFiles = 5;

    /// <summary>Dung lượng tối đa của một tệp bài nộp (byte).</summary>
    public const long MaxSubmissionFileBytes = 20_000_000;
}
