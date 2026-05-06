using FacultySync.Infrastructure;
using FacultySync.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace FacultySync.Pages
{
    public class NotificationsModel : PageModel
    {
        private readonly IConfiguration _config;

        public NotificationsModel(IConfiguration config)
        {
            _config = config;
        }

        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public bool HasLinkedStudentRecord { get; set; }
        public int LinkedStudentId { get; set; }
        public List<StudentNotification> Notifications { get; set; } = new();

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Student")
            {
                return RedirectToPage("/Dashboard");
            }

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            AcademicFeatureSupport.EnsureNotificationsTable(conn);

            LinkedStudentId = ResolveLinkedStudentId(conn);
            HasLinkedStudentRecord = LinkedStudentId > 0;
            if (!HasLinkedStudentRecord)
            {
                return Page();
            }

            string sql = @"
                SELECT notification_id, student_id, title, message, type, is_read, related_url, created_at
                FROM notifications
                WHERE student_id = @studentId
                ORDER BY created_at DESC";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", LinkedStudentId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                Notifications.Add(new StudentNotification
                {
                    NotificationId = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    Title = reader.GetString(2),
                    Message = reader.GetString(3),
                    Type = reader.GetString(4),
                    IsRead = !reader.IsDBNull(5) && reader.GetBoolean(5),
                    RelatedUrl = reader.GetString(6),
                    CreatedAt = reader.GetDateTime(7)
                });
            }

            return Page();
        }

        public IActionResult OnPostMarkRead(int notificationId)
        {
            return UpdateNotificationReadState(notificationId, true, false);
        }

        public IActionResult OnPostMarkAllRead()
        {
            return UpdateNotificationReadState(0, true, true);
        }

        private IActionResult UpdateNotificationReadState(int notificationId, bool isRead, bool markAll)
        {
            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Student")
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            AcademicFeatureSupport.EnsureNotificationsTable(conn);

            int studentId = ResolveLinkedStudentId(conn);
            if (studentId <= 0)
            {
                TempData["ErrorMessage"] = "This account is not linked to a student record yet.";
                return RedirectToPage();
            }

            string sql = markAll
                ? "UPDATE notifications SET is_read = @isRead WHERE student_id = @studentId"
                : "UPDATE notifications SET is_read = @isRead WHERE notification_id = @notificationId AND student_id = @studentId";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@isRead", isRead ? 1 : 0);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            if (!markAll)
            {
                cmd.Parameters.AddWithValue("@notificationId", notificationId);
            }
            cmd.ExecuteNonQuery();

            TempData["SuccessMessage"] = markAll ? "All notifications marked as read." : "Notification marked as read.";
            return RedirectToPage();
        }

        private int ResolveLinkedStudentId(MySqlConnection conn)
        {
            string email = HttpContext.Session.GetString("UserEmail") ?? "";
            if (string.IsNullOrWhiteSpace(email))
            {
                return 0;
            }

            using MySqlCommand cmd = new("SELECT student_id FROM students WHERE email = @email LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@email", email);
            object? result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }
    }
}
