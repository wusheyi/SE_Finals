namespace WebApp.Models;

internal static class DemoAccounts
{
    internal const string AdminId = "ADMIN001";
    internal const string DefaultAdminPassword = "admin123";
    internal const string DefaultStudentPassword = "123456";
    internal static readonly string[] ParticipantIds = ["C112156001", "C112156002", "C112156003", "C112156004"];

    internal static bool CanQuickSwitch(User user) =>
        user.Role is UserRole.Student or UserRole.Club && ParticipantIds.Contains(user.StudentId);

    internal static bool UsesDefaultPassword(string studentId, string password) =>
        studentId == AdminId ? password == DefaultAdminPassword :
        ParticipantIds.Contains(studentId) && password == DefaultStudentPassword;
}
