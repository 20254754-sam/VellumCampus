using VellumCampus.Infrastructure;
using VellumCampus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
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
        public string CurrentRole { get; set; } = "";
        public bool IsStudentRole => CurrentRole == "Student";
        public string PageDescription { get; set; } = "Stay updated on new tasks, status changes, and late submission reminders.";
        public string SectionTitle { get; set; } = "My Notifications";
        public string EmptyMessage { get; set; } = "No notifications yet.";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            CurrentRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (CurrentRole is not ("Student" or "Admin" or "Faculty"))
            {
                return RedirectToPage("/Dashboard");
            }

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";

            ConfigurePageCopy();

            try
            {
                string connString = _config.GetConnectionString("DefaultConnection")!;
                using MySqlConnection conn = new(connString);
                conn.Open();

                if (IsStudentRole)
                {
                    AcademicFeatureSupport.EnsureNotificationsTable(conn);

                    LinkedStudentId = ResolveLinkedStudentId(conn);
                    HasLinkedStudentRecord = LinkedStudentId > 0;
                    if (!HasLinkedStudentRecord)
                    {
                        return Page();
                    }

                    LoadStudentNotifications(conn);
                }
                else
                {
                    HasLinkedStudentRecord = true;
                    LoadRoleNotifications(conn);
                }
            }
            catch
            {
                ErrorMessage = "Notifications could not load right now. Check the database connection, then refresh the page.";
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

        private void ConfigurePageCopy()
        {
            if (CurrentRole == "Admin")
            {
                PageDescription = "Review pending approvals, enrollment requests, and student submissions in one place.";
                SectionTitle = "Admin Notifications";
                EmptyMessage = "No admin activity needs review.";
            }
            else if (CurrentRole == "Faculty")
            {
                PageDescription = "Track enrollment requests, student submissions, and class announcement review status.";
                SectionTitle = "Faculty Notifications";
                EmptyMessage = "No faculty activity needs review.";
            }
        }

        private void LoadStudentNotifications(MySqlConnection conn)
        {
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
                    Title = ReadString(reader, 2),
                    Message = ReadString(reader, 3),
                    Type = ReadString(reader, 4),
                    IsRead = !reader.IsDBNull(5) && reader.GetBoolean(5),
                    RelatedUrl = ReadString(reader, 6),
                    CreatedAt = ReadDateTime(reader, 7)
                });
            }
        }

        private void LoadRoleNotifications(MySqlConnection conn)
        {
            if (CurrentRole == "Admin")
            {
                LoadAdminAnnouncementApprovals(conn);
                LoadAdminEnrollmentRequests(conn);
                LoadAdminTaskSubmissions(conn);
            }
            else if (CurrentRole == "Faculty")
            {
                int facultyId = GetCurrentUserId();
                LoadFacultyEnrollmentRequests(conn, facultyId);
                LoadFacultyTaskSubmissions(conn, facultyId);
                LoadFacultyAnnouncementReviews(conn, facultyId);
            }

            Notifications = Notifications
                .OrderByDescending(item => item.CreatedAt)
                .Take(80)
                .ToList();
        }

        private void LoadAdminAnnouncementApprovals(MySqlConnection conn)
        {
            string sql = @"
                SELECT a.title, a.author_name, COALESCE(sub.subject_code, ''), COALESCE(a.target_section, ''), a.created_at
                FROM announcements a
                LEFT JOIN subjects sub ON sub.subject_id = a.subject_id
                WHERE a.status = 'Pending Approval'
                  AND COALESCE(a.type_label, 'Announcement') = 'Announcement'
                ORDER BY a.created_at DESC
                LIMIT 30";
            using MySqlCommand cmd = new(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string title = ReadString(reader, 0);
                string author = ReadString(reader, 1);
                string subjectCode = ReadString(reader, 2);
                string section = ReadString(reader, 3);
                string scope = FormatScope(subjectCode, section);
                AddRoleNotification(
                    "Announcement approval needed",
                    $"{author} posted \"{title}\"{scope}. Review it before publishing.",
                    "Announcement",
                    "/Dashboard",
                    ReadDateTime(reader, 4));
            }
        }

        private void LoadAdminEnrollmentRequests(MySqlConnection conn)
        {
            string sql = @"
                SELECT st.full_name, sub.subject_code, er.desired_section, COALESCE(er.faculty_reviewed_at, er.requested_at)
                FROM enrollment_requests er
                JOIN students st ON st.student_id = er.student_id
                JOIN subjects sub ON sub.subject_id = er.subject_id
                WHERE er.overall_status = 'Pending Admin'
                ORDER BY COALESCE(er.faculty_reviewed_at, er.requested_at) DESC
                LIMIT 30";
            using MySqlCommand cmd = new(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AddRoleNotification(
                    "Enrollment request needs encoding",
                    $"{ReadString(reader, 0)} was approved by faculty for {ReadString(reader, 1)} {ReadString(reader, 2)}. Encode or reject the request.",
                    "Enrollment",
                    "/EnrollmentRequests",
                    ReadDateTime(reader, 3));
            }
        }

        private void LoadAdminTaskSubmissions(MySqlConnection conn)
        {
            string sql = @"
                SELECT st.full_name, t.title, sub.subject_code, ts.submission_status, ts.submitted_at
                FROM task_submissions ts
                JOIN students st ON st.student_id = ts.student_id
                JOIN assignment_tasks t ON t.task_id = ts.task_id
                JOIN subjects sub ON sub.subject_id = t.subject_id
                ORDER BY ts.submitted_at DESC
                LIMIT 40";
            using MySqlCommand cmd = new(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AddRoleNotification(
                    "Student task submission",
                    $"{ReadString(reader, 0)} submitted \"{ReadString(reader, 1)}\" for {ReadString(reader, 2)}. Status: {ReadString(reader, 3)}.",
                    "Submission",
                    "/Tasks",
                    ReadDateTime(reader, 4));
            }
        }

        private void LoadFacultyEnrollmentRequests(MySqlConnection conn, int facultyId)
        {
            string sql = @"
                SELECT st.full_name, sub.subject_code, er.desired_section, er.requested_at
                FROM enrollment_requests er
                JOIN students st ON st.student_id = er.student_id
                JOIN subjects sub ON sub.subject_id = er.subject_id
                WHERE er.overall_status = 'Pending Faculty'
                  AND sub.faculty_id = @facultyId
                ORDER BY er.requested_at DESC
                LIMIT 30";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@facultyId", facultyId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AddRoleNotification(
                    "Enrollment request needs review",
                    $"{ReadString(reader, 0)} requested {ReadString(reader, 1)} {ReadString(reader, 2)}. Review the request.",
                    "Enrollment",
                    "/EnrollmentRequests",
                    ReadDateTime(reader, 3));
            }
        }

        private void LoadFacultyTaskSubmissions(MySqlConnection conn, int facultyId)
        {
            string sql = @"
                SELECT st.full_name, t.title, sub.subject_code, ts.submission_status, ts.submitted_at
                FROM task_submissions ts
                JOIN students st ON st.student_id = ts.student_id
                JOIN assignment_tasks t ON t.task_id = ts.task_id
                JOIN subjects sub ON sub.subject_id = t.subject_id
                WHERE t.created_by_user_id = @facultyId
                ORDER BY ts.submitted_at DESC
                LIMIT 40";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@facultyId", facultyId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AddRoleNotification(
                    "Student task submission",
                    $"{ReadString(reader, 0)} submitted \"{ReadString(reader, 1)}\" for {ReadString(reader, 2)}. Status: {ReadString(reader, 3)}.",
                    "Submission",
                    "/Tasks",
                    ReadDateTime(reader, 4));
            }
        }

        private void LoadFacultyAnnouncementReviews(MySqlConnection conn, int facultyId)
        {
            string sql = @"
                SELECT a.title, COALESCE(sub.subject_code, ''), COALESCE(a.target_section, ''), a.created_at
                FROM announcements a
                LEFT JOIN subjects sub ON sub.subject_id = a.subject_id
                WHERE a.status = 'Pending Approval'
                  AND COALESCE(a.type_label, 'Announcement') = 'Announcement'
                  AND a.author_user_id = @facultyId
                ORDER BY a.created_at DESC
                LIMIT 30";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@facultyId", facultyId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AddRoleNotification(
                    "Announcement waiting for admin",
                    $"Your announcement \"{ReadString(reader, 0)}\"{FormatScope(ReadString(reader, 1), ReadString(reader, 2))} is waiting for admin approval.",
                    "Announcement",
                    "/Dashboard",
                    ReadDateTime(reader, 3));
            }
        }

        private void AddRoleNotification(string title, string message, string type, string relatedUrl, DateTime createdAt)
        {
            Notifications.Add(new StudentNotification
            {
                Title = title,
                Message = message,
                Type = type,
                IsRead = false,
                RelatedUrl = relatedUrl,
                CreatedAt = createdAt
            });
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }

        private static string FormatScope(string subjectCode, string section)
        {
            string cleanSubject = string.IsNullOrWhiteSpace(subjectCode) ? "" : subjectCode.Trim();
            string cleanSection = string.IsNullOrWhiteSpace(section) ? "" : section.Trim();
            if (string.IsNullOrWhiteSpace(cleanSubject))
            {
                return "";
            }

            return string.IsNullOrWhiteSpace(cleanSection)
                ? $" for {cleanSubject}"
                : $" for {cleanSubject} {cleanSection}";
        }

        private static string ReadString(MySqlDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal) ? "" : reader.GetString(ordinal);
        }

        private static DateTime ReadDateTime(MySqlDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal) ? DateTime.Now : reader.GetDateTime(ordinal);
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
