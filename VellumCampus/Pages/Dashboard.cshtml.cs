using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using VellumCampus.Models;
using VellumCampus.Infrastructure;

namespace VellumCampus.Pages
{
    public class DashboardSubjectSummary
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public int StudentCount { get; set; }
    }

    public class AnnouncementItem
    {
        public int AnnouncementId { get; set; }
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public string Status { get; set; } = "";
        public string AuthorName { get; set; } = "";
        public string AuthorRole { get; set; } = "";
        public string ReviewerName { get; set; } = "";
        public string ReviewerNote { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public DateTime? PublishedAt { get; set; }
    }

    public class DashboardModel : PageModel
    {
        private readonly IConfiguration _config;
        public DashboardModel(IConfiguration config) { _config = config; }

        public string UserName { get; set; } = "";
        public string UserRole { get; set; } = "";
        public int TotalStudents { get; set; }
        public int TotalSubjects { get; set; }
        public int TodayAttendance { get; set; }
        public int LowGradeCount { get; set; }
        public int TotalFaculty { get; set; }
        public int PendingEnrollmentEncodes { get; set; }
        public int AssignedClassesCount { get; set; }
        public int FacultyStudentCount { get; set; }
        public int MissingGradeAlerts { get; set; }
        public int MissingAttendanceAlerts { get; set; }
        public List<Student> RecentStudents { get; set; } = new List<Student>();
        public List<Student> SelectedFacultySubjectStudents { get; set; } = new List<Student>();
        public Student? StudentProfile { get; set; }
        public List<Grade> StudentGrades { get; set; } = new List<Grade>();
        public int StudentPresentCount { get; set; }
        public int StudentAbsentCount { get; set; }
        public int StudentSubjectCount { get; set; }
        public bool HasLinkedStudentRecord { get; set; }
        public decimal StudentAverageGrade { get; set; }
        public List<Subject> StudentSubjects { get; set; } = new List<Subject>();
        public List<StudentNotification> RecentNotifications { get; set; } = new();
        public int StudentUnreadNotificationCount { get; set; }
        public int StudentPendingTaskCount { get; set; }
        public int SelectedSubjectId { get; set; }
        public string SelectedSubjectName { get; set; } = "";
        public int SelectedSubjectPresentCount { get; set; }
        public int SelectedSubjectAbsentCount { get; set; }
        public decimal SelectedSubjectAverageGrade { get; set; }
        public List<DashboardSubjectSummary> SubjectSummaries { get; set; } = new List<DashboardSubjectSummary>();
        public List<AnnouncementItem> ApprovedAnnouncements { get; set; } = new();
        public List<AnnouncementItem> PendingAnnouncements { get; set; } = new();
        public List<AnnouncementItem> MyAnnouncementSubmissions { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";

        public IActionResult OnGet(int? subjectId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserName = HttpContext.Session.GetString("UserName") ?? "";
            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";
            string userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
            int userId = int.TryParse(HttpContext.Session.GetString("UserId"), out int parsedUserId) ? parsedUserId : 0;

            string connString = _config.GetConnectionString("DefaultConnection")!;
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connString))
                {
                    conn.Open();
                    EnsureSubjectStudentTable(conn);
                    EnsureEnrollmentRequestsTable(conn);
                    EnsureAnnouncementsTable(conn);
                    AcademicFeatureSupport.EnsureFeatureTables(conn);

                    if (UserRole == "Student")
                    {
                        LoadStudentDashboard(conn, userEmail, subjectId);
                    }
                    else if (UserRole == "Faculty")
                    {
                        LoadFacultyDashboard(conn, userId, subjectId);
                    }
                    else
                    {
                        LoadAdminDashboard(conn);
                    }

                    LoadApprovedAnnouncements(conn);
                    if (UserRole == "Admin")
                    {
                        LoadPendingAnnouncements(conn);
                    }
                    else if (UserRole == "Faculty")
                    {
                        LoadFacultyAnnouncementSubmissions(conn, userId);
                    }
                }
            }
            catch (MySqlException)
            {
                ErrorMessage = "Your account signed in, but dashboard data could not be loaded from the database.";
            }
            catch (Exception)
            {
                ErrorMessage = UserRole == "Faculty"
                    ? "Your faculty account signed in, but the faculty dashboard could not finish loading."
                    : "Your account signed in, but the dashboard could not finish loading.";
            }

            return Page();
        }

        public IActionResult OnPostPublishAnnouncement(string title, string body)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            string role = HttpContext.Session.GetString("UserRole") ?? "";
            if (role != "Admin" && role != "Faculty")
            {
                return RedirectToPage();
            }

            title = (title ?? "").Trim();
            body = (body ?? "").Trim();
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
            {
                TempData["ErrorMessage"] = "Announcement title and message are required.";
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureAnnouncementsTable(conn);

            int authorId = int.TryParse(HttpContext.Session.GetString("UserId"), out int parsedUserId) ? parsedUserId : 0;
            string authorName = HttpContext.Session.GetString("UserName") ?? "";
            string status = role == "Admin" ? "Published" : "Pending Approval";

            string sql = @"
                INSERT INTO announcements (title, body, type_label, status, author_user_id, author_name, author_role, published_at)
                VALUES (@title, @body, @typeLabel, @status, @authorUserId, @authorName, @authorRole,
                        CASE WHEN @status = 'Published' THEN NOW() ELSE NULL END)";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@body", body);
            cmd.Parameters.AddWithValue("@typeLabel", "Announcement");
            cmd.Parameters.AddWithValue("@status", status);
            cmd.Parameters.AddWithValue("@authorUserId", authorId);
            cmd.Parameters.AddWithValue("@authorName", authorName);
            cmd.Parameters.AddWithValue("@authorRole", role);
            cmd.ExecuteNonQuery();

            if (role == "Admin")
            {
                NotifyAllStudents(conn, title, body);
            }

            TempData["SuccessMessage"] = role == "Admin"
                ? "Announcement published."
                : "Announcement submitted for admin approval.";
            return RedirectToPage();
        }

        public IActionResult OnPostReviewAnnouncement(int announcementId, string decision, string? reviewerNote)
        {
            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Admin")
            {
                return RedirectToPage();
            }

            bool approve = decision == "Approve";
            if (!approve && decision != "Reject")
            {
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureAnnouncementsTable(conn);

            string reviewerName = HttpContext.Session.GetString("UserName") ?? "";
            string sql = @"
                UPDATE announcements
                SET status = @status,
                    reviewer_name = @reviewerName,
                    reviewer_note = @reviewerNote,
                    reviewed_at = NOW(),
                    published_at = CASE WHEN @status = 'Published' THEN NOW() ELSE published_at END
                WHERE announcement_id = @announcementId
                  AND status = 'Pending Approval'";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@status", approve ? "Published" : "Rejected");
            cmd.Parameters.AddWithValue("@reviewerName", reviewerName);
            cmd.Parameters.AddWithValue("@reviewerNote", (reviewerNote ?? "").Trim());
            cmd.Parameters.AddWithValue("@announcementId", announcementId);
            int rows = cmd.ExecuteNonQuery();

            if (rows > 0 && approve)
            {
                using MySqlCommand detailCmd = new("SELECT title, body FROM announcements WHERE announcement_id = @announcementId LIMIT 1", conn);
                detailCmd.Parameters.AddWithValue("@announcementId", announcementId);
                using var reader = detailCmd.ExecuteReader();
                if (reader.Read())
                {
                    string title = reader.GetString(0);
                    string body = reader.GetString(1);
                    reader.Close();
                    NotifyAllStudents(conn, title, body);
                }
            }

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? approve ? "Announcement approved and published." : "Announcement rejected."
                : "That announcement is no longer pending approval.";
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteAnnouncement(int announcementId)
        {
            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Admin")
            {
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureAnnouncementsTable(conn);

            using MySqlCommand cmd = new("DELETE FROM announcements WHERE announcement_id = @announcementId", conn);
            cmd.Parameters.AddWithValue("@announcementId", announcementId);
            int rows = cmd.ExecuteNonQuery();

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? "Announcement deleted."
                : "That announcement could not be deleted.";
            return RedirectToPage();
        }

        private void LoadAdminDashboard(MySqlConnection conn)
        {
            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM students WHERE status = 'Active'", conn))
            {
                TotalStudents = Convert.ToInt32(cmd.ExecuteScalar());
            }

            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM users WHERE role = 'Faculty'", conn))
            {
                TotalFaculty = Convert.ToInt32(cmd.ExecuteScalar());
            }

            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM subjects", conn))
            {
                TotalSubjects = Convert.ToInt32(cmd.ExecuteScalar());
            }

            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM attendance WHERE attendance_date = CURDATE() AND status = 'Present'", conn))
            {
                TodayAttendance = Convert.ToInt32(cmd.ExecuteScalar());
            }

            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM enrollment_requests WHERE overall_status = 'Pending Admin'", conn))
            {
                PendingEnrollmentEncodes = Convert.ToInt32(cmd.ExecuteScalar());
            }

            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(DISTINCT student_id) FROM grades WHERE final_grade < 75 AND final_grade > 0", conn))
            {
                LowGradeCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string summarySql = @"
                SELECT sub.subject_id, sub.subject_code, sub.subject_name, COUNT(DISTINCT ss.student_id) AS student_count
                FROM subjects sub
                LEFT JOIN subject_students ss
                    ON sub.subject_id = ss.subject_id
                   AND ss.is_active = 1
                GROUP BY sub.subject_id, sub.subject_code, sub.subject_name
                ORDER BY sub.subject_code";
            using (MySqlCommand cmd = new MySqlCommand(summarySql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    SubjectSummaries.Add(new DashboardSubjectSummary
                    {
                        SubjectId = reader.GetInt32(0),
                        SubjectCode = reader.GetString(1),
                        SubjectName = reader.GetString(2),
                        StudentCount = reader.IsDBNull(3) ? 0 : reader.GetInt32(3)
                    });
                }
            }

            string recentSql = "SELECT student_id, student_number, full_name, course, year_level, status FROM students ORDER BY student_id DESC LIMIT 5";
            using (MySqlCommand cmd = new MySqlCommand(recentSql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    RecentStudents.Add(new Student
                    {
                        StudentId = reader.GetInt32(0),
                        StudentNumber = reader.GetString(1),
                        FullName = reader.GetString(2),
                        Course = reader.IsDBNull(3) ? "" : reader.GetString(3),
                        YearLevel = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                        Status = reader.IsDBNull(5) ? "Active" : reader.GetString(5)
                    });
                }
            }
        }

        private void LoadApprovedAnnouncements(MySqlConnection conn)
        {
            ApprovedAnnouncements = LoadAnnouncements(conn,
                "WHERE a.status = 'Published' AND COALESCE(a.type_label, 'Announcement') = 'Announcement' ORDER BY COALESCE(a.published_at, a.created_at) DESC LIMIT 12",
                null);
        }

        private void LoadPendingAnnouncements(MySqlConnection conn)
        {
            PendingAnnouncements = LoadAnnouncements(conn,
                "WHERE a.status = 'Pending Approval' AND COALESCE(a.type_label, 'Announcement') = 'Announcement' ORDER BY a.created_at DESC",
                null);
        }

        private void LoadFacultyAnnouncementSubmissions(MySqlConnection conn, int facultyId)
        {
            MyAnnouncementSubmissions = LoadAnnouncements(conn,
                "WHERE a.author_user_id = @authorUserId AND COALESCE(a.type_label, 'Announcement') = 'Announcement' ORDER BY a.created_at DESC LIMIT 10",
                cmd => cmd.Parameters.AddWithValue("@authorUserId", facultyId));
        }

        private List<AnnouncementItem> LoadAnnouncements(MySqlConnection conn, string whereClause, Action<MySqlCommand>? bind)
        {
            List<AnnouncementItem> items = new();
            string sql = @"
                SELECT a.announcement_id, a.title, a.body, a.status,
                       COALESCE(a.author_name, ''), COALESCE(a.author_role, ''),
                       COALESCE(a.reviewer_name, ''), COALESCE(a.reviewer_note, ''),
                       a.created_at, a.published_at
                FROM announcements a
                " + whereClause;
            using MySqlCommand cmd = new(sql, conn);
            bind?.Invoke(cmd);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new AnnouncementItem
                {
                    AnnouncementId = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Body = reader.GetString(2),
                    Status = reader.GetString(3),
                    AuthorName = reader.GetString(4),
                    AuthorRole = reader.GetString(5),
                    ReviewerName = reader.GetString(6),
                    ReviewerNote = reader.GetString(7),
                    CreatedAt = reader.GetDateTime(8),
                    PublishedAt = reader.IsDBNull(9) ? null : reader.GetDateTime(9)
                });
            }

            return items;
        }

        private void LoadFacultyDashboard(MySqlConnection conn, int facultyId, int? subjectId)
        {
            using (MySqlCommand cmd = new MySqlCommand("SELECT COUNT(*) FROM subjects WHERE faculty_id = @facultyId", conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                AssignedClassesCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string studentCountSql = @"
                SELECT COUNT(DISTINCT ss.student_id)
                FROM subject_students ss
                JOIN subjects sub ON ss.subject_id = sub.subject_id
                WHERE sub.faculty_id = @facultyId
                  AND ss.is_active = 1";
            using (MySqlCommand cmd = new MySqlCommand(studentCountSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                FacultyStudentCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string presentSql = @"
                SELECT COUNT(*)
                FROM attendance a
                JOIN subjects sub ON a.subject_id = sub.subject_id
                WHERE sub.faculty_id = @facultyId
                  AND a.attendance_date = CURDATE()
                  AND a.status = 'Present'";
            using (MySqlCommand cmd = new MySqlCommand(presentSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                TodayAttendance = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string missingGradeSql = @"
                SELECT COUNT(*)
                FROM subjects sub
                WHERE sub.faculty_id = @facultyId
                  AND NOT EXISTS (
                      SELECT 1
                      FROM grades g
                      WHERE g.subject_id = sub.subject_id
                  )";
            using (MySqlCommand cmd = new MySqlCommand(missingGradeSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                MissingGradeAlerts = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string missingAttendanceSql = @"
                SELECT COUNT(*)
                FROM subjects sub
                WHERE sub.faculty_id = @facultyId
                  AND NOT EXISTS (
                      SELECT 1
                      FROM attendance a
                      WHERE a.subject_id = sub.subject_id
                        AND a.attendance_date = CURDATE()
                  )";
            using (MySqlCommand cmd = new MySqlCommand(missingAttendanceSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                MissingAttendanceAlerts = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string lowGradeSql = @"
                SELECT COUNT(DISTINCT g.student_id)
                FROM grades g
                JOIN subjects sub ON g.subject_id = sub.subject_id
                WHERE sub.faculty_id = @facultyId
                  AND g.final_grade < 75
                  AND g.final_grade > 0";
            using (MySqlCommand cmd = new MySqlCommand(lowGradeSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                LowGradeCount = Convert.ToInt32(cmd.ExecuteScalar());
            }

            string summarySql = @"
                SELECT sub.subject_id, sub.subject_code, sub.subject_name, COUNT(DISTINCT ss.student_id) AS student_count
                FROM subjects sub
                LEFT JOIN subject_students ss
                    ON sub.subject_id = ss.subject_id
                   AND ss.is_active = 1
                WHERE sub.faculty_id = @facultyId
                GROUP BY sub.subject_id, sub.subject_code, sub.subject_name
                ORDER BY sub.subject_code";
            using (MySqlCommand cmd = new MySqlCommand(summarySql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        SubjectSummaries.Add(new DashboardSubjectSummary
                        {
                            SubjectId = reader.GetInt32(0),
                            SubjectCode = reader.GetString(1),
                            SubjectName = reader.GetString(2),
                            StudentCount = reader.IsDBNull(3) ? 0 : reader.GetInt32(3)
                        });
                    }
                }
            }

            string recentSql = @"
                SELECT DISTINCT s.student_id, s.student_number, s.full_name, s.course, s.year_level, ss.section, s.status
                FROM students s
                JOIN subject_students ss ON s.student_id = ss.student_id AND ss.is_active = 1
                JOIN subjects sub ON ss.subject_id = sub.subject_id
                WHERE sub.faculty_id = @facultyId
                ORDER BY s.full_name
                LIMIT 5";
            using (MySqlCommand cmd = new MySqlCommand(recentSql, conn))
            {
                cmd.Parameters.AddWithValue("@facultyId", facultyId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        RecentStudents.Add(new Student
                        {
                            StudentId = reader.GetInt32(0),
                            StudentNumber = reader.GetString(1),
                            FullName = reader.GetString(2),
                            Course = reader.IsDBNull(3) ? "" : reader.GetString(3),
                            YearLevel = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                            Section = reader.IsDBNull(5) ? "" : reader.GetString(5),
                            Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6)
                        });
                    }
                }
            }

            if (SubjectSummaries.Count > 0)
            {
                SelectedSubjectId = subjectId.HasValue && SubjectSummaries.Any(s => s.SubjectId == subjectId.Value)
                    ? subjectId.Value
                    : SubjectSummaries[0].SubjectId;

                DashboardSubjectSummary? selectedSubject = SubjectSummaries.FirstOrDefault(s => s.SubjectId == SelectedSubjectId);
                SelectedSubjectName = selectedSubject == null
                    ? ""
                    : $"{selectedSubject.SubjectCode} - {selectedSubject.SubjectName}";

                string subjectStudentsSql = @"
                    SELECT DISTINCT s.student_id, s.student_number, s.full_name, s.course, s.year_level, ss.section, s.status
                    FROM students s
                    JOIN subject_students ss ON s.student_id = ss.student_id
                    WHERE ss.subject_id = @subjectId
                      AND ss.is_active = 1
                    ORDER BY s.full_name";
                using (MySqlCommand cmd = new MySqlCommand(subjectStudentsSql, conn))
                {
                    cmd.Parameters.AddWithValue("@subjectId", SelectedSubjectId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            SelectedFacultySubjectStudents.Add(new Student
                            {
                                StudentId = reader.GetInt32(0),
                                StudentNumber = reader.GetString(1),
                                FullName = reader.GetString(2),
                                Course = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                YearLevel = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                                Section = reader.IsDBNull(5) ? "" : reader.GetString(5),
                                Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6)
                            });
                        }
                    }
                }
            }
        }

        private void LoadStudentDashboard(MySqlConnection conn, string userEmail, int? subjectId)
        {
            string profileSql = @"SELECT student_id, student_number, full_name, email, course, year_level, status
                                  FROM students
                                  WHERE email = @email
                                  LIMIT 1";

            using (MySqlCommand cmd = new MySqlCommand(profileSql, conn))
            {
                cmd.Parameters.AddWithValue("@email", userEmail);
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        StudentProfile = new Student
                        {
                            StudentId = reader.GetInt32(0),
                            StudentNumber = reader.GetString(1),
                            FullName = reader.GetString(2),
                            Email = reader.IsDBNull(3) ? "" : reader.GetString(3),
                            Course = reader.IsDBNull(4) ? "" : reader.GetString(4),
                            YearLevel = reader.IsDBNull(5) ? 0 : reader.GetInt32(5),
                            Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6)
                        };
                    }
                }
            }

            if (StudentProfile == null)
            {
                HasLinkedStudentRecord = false;
                return;
            }

            HasLinkedStudentRecord = true;

            string subjectSql = @"
                SELECT DISTINCT sub.subject_id, sub.subject_code, sub.subject_name, ss.section
                FROM subjects sub
                JOIN subject_students ss
                    ON sub.subject_id = ss.subject_id
                   AND ss.student_id = @studentId
                   AND ss.is_active = 1
                ORDER BY sub.subject_code";
            using (MySqlCommand cmd = new MySqlCommand(subjectSql, conn))
            {
                cmd.Parameters.AddWithValue("@studentId", StudentProfile.StudentId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StudentSubjects.Add(new Subject
                        {
                            SubjectId = reader.GetInt32(0),
                            SubjectCode = reader.GetString(1),
                            SubjectName = reader.GetString(2),
                            Section = reader.IsDBNull(3) ? "" : reader.GetString(3)
                        });
                    }
                }
            }

            string gradeSql = @"
                SELECT g.grade_id, g.student_id, s.student_number, s.full_name,
                       g.subject_id, sub.subject_code, sub.subject_name,
                       g.prelim, g.midterm, g.finals, g.final_grade, g.remarks
                FROM grades g
                JOIN students s ON g.student_id = s.student_id
                JOIN subjects sub ON g.subject_id = sub.subject_id
                WHERE g.student_id = @studentId
                ORDER BY sub.subject_code";

            using (MySqlCommand cmd = new MySqlCommand(gradeSql, conn))
            {
                cmd.Parameters.AddWithValue("@studentId", StudentProfile.StudentId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        StudentGrades.Add(new Grade
                        {
                            GradeId = reader.GetInt32(0),
                            StudentId = reader.GetInt32(1),
                            StudentNumber = reader.GetString(2),
                            StudentName = reader.GetString(3),
                            SubjectId = reader.GetInt32(4),
                            SubjectCode = reader.GetString(5),
                            SubjectName = reader.GetString(6),
                            Prelim = reader.IsDBNull(7) ? 0 : reader.GetDecimal(7),
                            Midterm = reader.IsDBNull(8) ? 0 : reader.GetDecimal(8),
                            Finals = reader.IsDBNull(9) ? 0 : reader.GetDecimal(9),
                            FinalGrade = reader.IsDBNull(10) ? 0 : reader.GetDecimal(10),
                            Remarks = reader.IsDBNull(11) ? "" : reader.GetString(11)
                        });
                    }
                }
            }

            string attendanceSql = @"
                SELECT
                    SUM(CASE WHEN status = 'Present' THEN 1 ELSE 0 END) AS present_count,
                    SUM(CASE WHEN status = 'Absent' THEN 1 ELSE 0 END) AS absent_count
                FROM attendance
                WHERE student_id = @studentId";

            using (MySqlCommand cmd = new MySqlCommand(attendanceSql, conn))
            {
                cmd.Parameters.AddWithValue("@studentId", StudentProfile.StudentId);
                using (var reader = cmd.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        StudentPresentCount = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                        StudentAbsentCount = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                    }
                }
            }

            StudentSubjectCount = StudentSubjects.Count;
            StudentAverageGrade = StudentGrades.Count == 0 ? 0 : Math.Round(StudentGrades.Average(g => g.FinalGrade), 2);
            StudentPendingTaskCount = LoadPendingTaskCount(conn, StudentProfile.StudentId);
            StudentUnreadNotificationCount = LoadUnreadNotificationCount(conn, StudentProfile.StudentId);
            RecentNotifications = LoadRecentNotifications(conn, StudentProfile.StudentId);

            if (StudentSubjects.Count > 0)
            {
                SelectedSubjectId = subjectId.HasValue && StudentSubjects.Any(s => s.SubjectId == subjectId.Value)
                    ? subjectId.Value
                    : StudentSubjects[0].SubjectId;

                Subject? selectedSubject = StudentSubjects.FirstOrDefault(s => s.SubjectId == SelectedSubjectId);
                SelectedSubjectName = selectedSubject == null
                    ? ""
                    : string.IsNullOrWhiteSpace(selectedSubject.Section)
                        ? selectedSubject.SubjectCode
                        : $"{selectedSubject.SubjectCode} ({selectedSubject.Section})";

                string subjectAttendanceSql = @"
                    SELECT
                        SUM(CASE WHEN status = 'Present' THEN 1 ELSE 0 END),
                        SUM(CASE WHEN status = 'Absent' THEN 1 ELSE 0 END)
                    FROM attendance
                    WHERE student_id = @studentId
                      AND subject_id = @subjectId";
                using (MySqlCommand cmd = new MySqlCommand(subjectAttendanceSql, conn))
                {
                    cmd.Parameters.AddWithValue("@studentId", StudentProfile.StudentId);
                    cmd.Parameters.AddWithValue("@subjectId", SelectedSubjectId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            SelectedSubjectPresentCount = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                            SelectedSubjectAbsentCount = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                        }
                    }
                }

                string subjectAverageSql = @"
                    SELECT COALESCE(AVG(final_grade), 0)
                    FROM grades
                    WHERE student_id = @studentId
                      AND subject_id = @subjectId
                      AND final_grade > 0";
                using (MySqlCommand cmd = new MySqlCommand(subjectAverageSql, conn))
                {
                    cmd.Parameters.AddWithValue("@studentId", StudentProfile.StudentId);
                    cmd.Parameters.AddWithValue("@subjectId", SelectedSubjectId);
                    SelectedSubjectAverageGrade = Math.Round(Convert.ToDecimal(cmd.ExecuteScalar()), 2);
                }
            }
        }

        private int LoadPendingTaskCount(MySqlConnection conn, int studentId)
        {
            string sql = @"
                SELECT COUNT(*)
                FROM assignment_tasks t
                JOIN subject_students ss
                    ON ss.subject_id = t.subject_id
                   AND ss.student_id = @studentId
                   AND ss.is_active = 1
                LEFT JOIN task_submissions ts
                    ON ts.task_id = t.task_id
                   AND ts.student_id = @studentId
                WHERE ts.submission_id IS NULL";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private int LoadUnreadNotificationCount(MySqlConnection conn, int studentId)
        {
            using MySqlCommand cmd = new("SELECT COUNT(*) FROM notifications WHERE student_id = @studentId AND is_read = 0", conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private List<StudentNotification> LoadRecentNotifications(MySqlConnection conn, int studentId)
        {
            List<StudentNotification> items = new();
            string sql = @"
                SELECT notification_id, student_id, title, message, type, is_read, related_url, created_at
                FROM notifications
                WHERE student_id = @studentId
                ORDER BY created_at DESC
                LIMIT 3";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new StudentNotification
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

            return items;
        }

        private void NotifyAllStudents(MySqlConnection conn, string title, string body)
        {
            string sql = "SELECT student_id FROM students";
            using MySqlCommand cmd = new(sql, conn);
            using var reader = cmd.ExecuteReader();
            List<int> studentIds = new();
            while (reader.Read())
            {
                studentIds.Add(reader.GetInt32(0));
            }
            reader.Close();

            foreach (int studentId in studentIds.Distinct())
            {
                AcademicFeatureSupport.CreateNotification(
                    conn,
                    studentId,
                    title,
                    body,
                    "Announcement",
                    "/Dashboard");
            }
        }

        private void EnsureSubjectStudentTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS subject_students (
                    subject_student_id INT PRIMARY KEY AUTO_INCREMENT,
                    subject_id INT NOT NULL,
                    student_id INT NOT NULL,
                    section VARCHAR(50) NOT NULL DEFAULT '',
                    is_active TINYINT(1) NOT NULL DEFAULT 1,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    UNIQUE KEY uk_subject_student (subject_id, student_id),
                    CONSTRAINT fk_subject_students_subject FOREIGN KEY (subject_id) REFERENCES subjects(subject_id),
                    CONSTRAINT fk_subject_students_student FOREIGN KEY (student_id) REFERENCES students(student_id)
                )";
            using (MySqlCommand createCmd = new MySqlCommand(createSql, conn))
            {
                createCmd.ExecuteNonQuery();
            }

            string addSectionColumnSql = @"
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'subject_students'
                  AND COLUMN_NAME = 'section'";
            using (MySqlCommand checkCmd = new(addSectionColumnSql, conn))
            {
                if (Convert.ToInt32(checkCmd.ExecuteScalar()) == 0)
                {
                    using MySqlCommand alterCmd = new("ALTER TABLE subject_students ADD COLUMN section VARCHAR(50) NOT NULL DEFAULT '' AFTER student_id", conn);
                    alterCmd.ExecuteNonQuery();
                }
            }

            string seedSql = @"
                INSERT INTO subject_students (subject_id, student_id, section, is_active)
                SELECT roster.subject_id, roster.student_id, '', 1
                FROM (
                    SELECT DISTINCT subject_id, student_id
                    FROM grades
                    UNION
                    SELECT DISTINCT subject_id, student_id
                    FROM attendance
                ) roster
                LEFT JOIN subject_students ss
                    ON ss.subject_id = roster.subject_id
                   AND ss.student_id = roster.student_id
                WHERE ss.subject_student_id IS NULL";
            using (MySqlCommand seedCmd = new(seedSql, conn))
            {
                seedCmd.ExecuteNonQuery();
            }
        }

        private void EnsureAnnouncementsTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS announcements (
                    announcement_id INT PRIMARY KEY AUTO_INCREMENT,
                    title VARCHAR(160) NOT NULL,
                    body TEXT NOT NULL,
                    type_label VARCHAR(30) NOT NULL DEFAULT 'Announcement',
                    status VARCHAR(30) NOT NULL DEFAULT 'Pending Approval',
                    author_user_id INT NOT NULL,
                    author_name VARCHAR(120) NOT NULL DEFAULT '',
                    author_role VARCHAR(20) NOT NULL DEFAULT '',
                    reviewer_name VARCHAR(120) NULL,
                    reviewer_note VARCHAR(255) NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    reviewed_at DATETIME NULL,
                    published_at DATETIME NULL
                )";
            using MySqlCommand createCmd = new(createSql, conn);
            createCmd.ExecuteNonQuery();
        }

        private void EnsureEnrollmentRequestsTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS enrollment_requests (
                    request_id INT PRIMARY KEY AUTO_INCREMENT,
                    student_id INT NOT NULL,
                    subject_id INT NOT NULL,
                    desired_section VARCHAR(10) NOT NULL,
                    faculty_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
                    admin_status VARCHAR(20) NOT NULL DEFAULT 'Waiting',
                    overall_status VARCHAR(30) NOT NULL DEFAULT 'Pending Faculty',
                    faculty_notes VARCHAR(255) NULL,
                    admin_notes VARCHAR(255) NULL,
                    requested_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    faculty_reviewed_at DATETIME NULL,
                    admin_reviewed_at DATETIME NULL,
                    CONSTRAINT fk_enrollment_requests_student FOREIGN KEY (student_id) REFERENCES students(student_id),
                    CONSTRAINT fk_enrollment_requests_subject FOREIGN KEY (subject_id) REFERENCES subjects(subject_id)
                )";
            using MySqlCommand createCmd = new(createSql, conn);
            createCmd.ExecuteNonQuery();
        }
    }
}
