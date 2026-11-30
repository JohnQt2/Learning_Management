namespace LMS.Constants;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Lecturer = "Lecturer";
    public const string Student = "Student";

    public static bool IsValid(string role) => role is Admin or Lecturer or Student;
}

public static class QuizStatus
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string Closed = "Closed";
}

public static class AttemptStatus
{
    public const string Submitted = "Submitted";
}
