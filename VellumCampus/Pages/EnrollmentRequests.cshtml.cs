using VellumCampus.Models;
using VellumCampus.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
{
    public class RequestSectionOption
    {
        public string Code { get; set; } = "";
        public int FilledSeats { get; set; }
        public int PendingSeats { get; set; }
        public int Capacity { get; set; } = 35;
        public int RemainingSeats => Math.Max(0, Capacity - FilledSeats - PendingSeats);
        public bool IsFull => RemainingSeats <= 0;
    }

    public class EnrollmentRequestItem
    {
        public int RequestId { get; set; }
        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string StudentEmail { get; set; } = "";
        public string StudentCourse { get; set; } = "";
        public int StudentYearLevel { get; set; }
        public string StudentStatus { get; set; } = "";
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string DesiredSection { get; set; } = "";
        public string FacultyStatus { get; set; } = "";
        public string AdminStatus { get; set; } = "";
        public string OverallStatus { get; set; } = "";
        public DateTime RequestedAt { get; set; }
        public string FacultyNotes { get; set; } = "";
        public string AdminNotes { get; set; } = "";
    }

    public class EnrollmentRequestsModel : PageModel
    {
        private readonly IConfiguration _config;

        public EnrollmentRequestsModel(IConfiguration config)
        {
            _config = config;
        }

        public string UserRole { get; set; } = "";
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public Dictionary<int, string> SubjectOptions { get; set; } = new();
        public List<RequestSectionOption> SectionOptions { get; set; } = new();
        public List<EnrollmentRequestItem> StudentRequests { get; set; } = new();
        public List<EnrollmentRequestItem> FacultyRequests { get; set; } = new();
        public List<EnrollmentRequestItem> AdminRequests { get; set; } = new();
        public int SelectedSubjectId { get; set; }
        public string SelectedSection { get; set; } = "";
        public bool HasLinkedStudentRecord { get; set; }
        public int LinkedStudentId { get; set; }

        public IActionResult OnGet(int? subjectId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSubjectStudentTable(conn);
            EnsureEnrollmentRequestsTable(conn);

            if (UserRole == "Student")
            {
                LoadStudentContext(conn, subjectId);
            }
            else if (UserRole == "Faculty")
            {
                LoadFacultyRequests(conn);
            }
            else if (UserRole == "Admin")
            {
                LoadAdminRequests(conn);
            }
            else
            {
                return RedirectToPage("/Dashboard");
            }

            return Page();
        }

        public IActionResult OnPostSubmitRequest(int subjectId, string desiredSection)
        {
            if (!EnsureRole("Student"))
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSubjectStudentTable(conn);
            EnsureEnrollmentRequestsTable(conn);

            int studentId = ResolveLinkedStudentId(conn);
            if (studentId == 0)
            {
                TempData["ErrorMessage"] = "This account is not linked to a student record yet.";
                return RedirectToPage();
            }

            if (!SubjectExists(conn, subjectId))
            {
                TempData["ErrorMessage"] = "Select a valid subject.";
                return RedirectToPage();
            }

            string subjectCode = GetSubjectCode(conn, subjectId);
            string[] sectionCodes = GetSectionCodes(subjectCode);
            if (!sectionCodes.Contains(desiredSection))
            {
                TempData["ErrorMessage"] = "Choose a valid section.";
                return RedirectToPage(new { subjectId });
            }

            if (IsAlreadyEnrolled(conn, studentId, subjectId))
            {
                TempData["ErrorMessage"] = "You are already enrolled in this subject.";
                return RedirectToPage(new { subjectId });
            }

            if (HasOpenRequest(conn, studentId, subjectId))
            {
                TempData["ErrorMessage"] = "You already have an active request for this subject.";
                return RedirectToPage(new { subjectId });
            }

            if (GetSectionLoad(conn, subjectId, desiredSection) >= 35)
            {
                TempData["ErrorMessage"] = "That section is already full. Please choose another section.";
                return RedirectToPage(new { subjectId });
            }

            string sql = @"
                INSERT INTO enrollment_requests (
                    student_id, subject_id, desired_section,
                    faculty_status, admin_status, overall_status, requested_at
                )
                VALUES (@studentId, @subjectId, @desiredSection, 'Pending', 'Waiting', 'Pending Faculty', NOW())";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@desiredSection", desiredSection);
            cmd.ExecuteNonQuery();

            TempData["SuccessMessage"] = "Subject request submitted successfully.";
            return RedirectToPage(new { subjectId });
        }

        public IActionResult OnPostFacultyReview(int requestId, string decision, string? facultyNotes)
        {
            if (!EnsureRole("Faculty"))
            {
                return RedirectToPage("/Dashboard");
            }

            bool isApproval = decision == "Approve";
            if (!isApproval && decision != "Reject")
            {
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureEnrollmentRequestsTable(conn);

            string sql = @"
                UPDATE enrollment_requests er
                JOIN subjects sub ON er.subject_id = sub.subject_id
                SET er.faculty_status = @facultyStatus,
                    er.admin_status = @adminStatus,
                    er.overall_status = @overallStatus,
                    er.faculty_notes = @facultyNotes,
                    er.faculty_reviewed_at = NOW()
                WHERE er.request_id = @requestId
                  AND sub.faculty_id = @facultyId
                  AND er.overall_status = 'Pending Faculty'";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@facultyStatus", isApproval ? "Approved" : "Rejected");
            cmd.Parameters.AddWithValue("@adminStatus", isApproval ? "Pending" : "Closed");
            cmd.Parameters.AddWithValue("@overallStatus", isApproval ? "Pending Admin" : "Rejected by Faculty");
            cmd.Parameters.AddWithValue("@facultyNotes", facultyNotes ?? "");
            cmd.Parameters.AddWithValue("@requestId", requestId);
            cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            EnrollmentRequestItem? request = LoadRequestById(conn, requestId);
            int rows = cmd.ExecuteNonQuery();

            if (rows > 0 && request != null)
            {
                AcademicFeatureSupport.EnsureNotificationsTable(conn);
                AcademicFeatureSupport.CreateNotification(
                    conn,
                    request.StudentId,
                    "Enrollment request updated",
                    $"Your request for {request.SubjectCode} was {(isApproval ? "approved by faculty and sent to admin" : "rejected by faculty")}.",
                    "Enrollment",
                    "/EnrollmentRequests");
            }

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? $"Request {decision.ToLowerInvariant()}d."
                : "That request could not be updated.";
            return RedirectToPage();
        }

        public IActionResult OnPostAdminEncode(int requestId, string? adminNotes)
        {
            if (!EnsureRole("Admin"))
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSubjectStudentTable(conn);
            EnsureEnrollmentRequestsTable(conn);

            EnrollmentRequestItem? request = LoadRequestById(conn, requestId);
            if (request == null || request.OverallStatus != "Pending Admin")
            {
                TempData["ErrorMessage"] = "That request is no longer available for encoding.";
                return RedirectToPage();
            }

            if (IsAlreadyEnrolled(conn, request.StudentId, request.SubjectId))
            {
                TempData["ErrorMessage"] = "This student is already enrolled in that subject.";
                return RedirectToPage();
            }

            if (GetSectionLoad(conn, request.SubjectId, request.DesiredSection) >= 35)
            {
                TempData["ErrorMessage"] = "That requested section is full now. Ask the student to submit a different section.";
                return RedirectToPage();
            }

            string enrollSql = @"
                INSERT INTO subject_students (subject_id, student_id, section, is_active)
                VALUES (@subjectId, @studentId, @section, 1)
                ON DUPLICATE KEY UPDATE section = @section, is_active = 1";
            using (MySqlCommand enrollCmd = new(enrollSql, conn))
            {
                enrollCmd.Parameters.AddWithValue("@subjectId", request.SubjectId);
                enrollCmd.Parameters.AddWithValue("@studentId", request.StudentId);
                enrollCmd.Parameters.AddWithValue("@section", request.DesiredSection);
                enrollCmd.ExecuteNonQuery();
            }

            string updateSql = @"
                UPDATE enrollment_requests
                SET admin_status = 'Encoded',
                    overall_status = 'Encoded',
                    admin_notes = @adminNotes,
                    admin_reviewed_at = NOW()
                WHERE request_id = @requestId";
            using MySqlCommand updateCmd = new(updateSql, conn);
            updateCmd.Parameters.AddWithValue("@adminNotes", adminNotes ?? "");
            updateCmd.Parameters.AddWithValue("@requestId", requestId);
            updateCmd.ExecuteNonQuery();

            AcademicFeatureSupport.EnsureNotificationsTable(conn);
            AcademicFeatureSupport.CreateNotification(
                conn,
                request.StudentId,
                "Enrollment request encoded",
                $"Your request for {request.SubjectCode} was approved and encoded into {request.DesiredSection}.",
                "Enrollment",
                "/EnrollmentRequests");

            TempData["SuccessMessage"] = "Request encoded into the system.";
            return RedirectToPage();
        }

        public IActionResult OnPostAdminReject(int requestId, string? adminNotes)
        {
            if (!EnsureRole("Admin"))
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureEnrollmentRequestsTable(conn);

            string sql = @"
                UPDATE enrollment_requests
                SET admin_status = 'Rejected',
                    overall_status = 'Rejected by Admin',
                    admin_notes = @adminNotes,
                    admin_reviewed_at = NOW()
                WHERE request_id = @requestId
                  AND overall_status = 'Pending Admin'";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@requestId", requestId);
            cmd.Parameters.AddWithValue("@adminNotes", adminNotes ?? "");
            EnrollmentRequestItem? request = LoadRequestById(conn, requestId);
            int rows = cmd.ExecuteNonQuery();

            if (rows > 0 && request != null)
            {
                AcademicFeatureSupport.EnsureNotificationsTable(conn);
                AcademicFeatureSupport.CreateNotification(
                    conn,
                    request.StudentId,
                    "Enrollment request rejected",
                    $"Your request for {request.SubjectCode} was rejected by admin.",
                    "Enrollment",
                    "/EnrollmentRequests");
            }

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? "Request rejected."
                : "That request could not be updated.";
            return RedirectToPage();
        }

        private void LoadStudentContext(MySqlConnection conn, int? subjectId)
        {
            LinkedStudentId = ResolveLinkedStudentId(conn);
            HasLinkedStudentRecord = LinkedStudentId > 0;
            if (!HasLinkedStudentRecord)
            {
                return;
            }

            string subjectSql = @"
                SELECT sub.subject_id, sub.subject_code, sub.subject_name
                FROM subjects sub
                WHERE sub.faculty_id IS NOT NULL
                ORDER BY sub.subject_code";
            using (MySqlCommand cmd = new(subjectSql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    SubjectOptions[reader.GetInt32(0)] = $"{reader.GetString(1)} - {reader.GetString(2)}";
                }
            }

            if (SubjectOptions.Count > 0)
            {
                SelectedSubjectId = subjectId.HasValue && SubjectOptions.ContainsKey(subjectId.Value)
                    ? subjectId.Value
                    : SubjectOptions.Keys.First();
                LoadSectionOptions(conn, SelectedSubjectId);
            }

            StudentRequests = LoadRequests(conn, "WHERE er.student_id = @studentId ORDER BY er.requested_at DESC", cmd =>
            {
                cmd.Parameters.AddWithValue("@studentId", LinkedStudentId);
            });
        }

        private void LoadFacultyRequests(MySqlConnection conn)
        {
            FacultyRequests = LoadRequests(conn, @"
                JOIN subjects sub2 ON er.subject_id = sub2.subject_id
                WHERE sub2.faculty_id = @facultyId
                ORDER BY CASE WHEN er.overall_status = 'Pending Faculty' THEN 0 ELSE 1 END, er.requested_at DESC", cmd =>
            {
                cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            });
        }

        private void LoadAdminRequests(MySqlConnection conn)
        {
            AdminRequests = LoadRequests(conn, "WHERE er.overall_status = 'Pending Admin' OR er.overall_status = 'Encoded' OR er.overall_status = 'Rejected by Admin' ORDER BY CASE WHEN er.overall_status = 'Pending Admin' THEN 0 ELSE 1 END, er.requested_at DESC", null);
        }

        private List<EnrollmentRequestItem> LoadRequests(MySqlConnection conn, string whereClause, Action<MySqlCommand>? bind)
        {
            List<EnrollmentRequestItem> items = new();
            string sql = @"
                SELECT er.request_id, er.student_id, s.student_number, s.full_name,
                       COALESCE(s.email, ''), COALESCE(s.course, ''), COALESCE(s.year_level, 0), COALESCE(s.status, 'Unknown'),
                       er.subject_id, sub.subject_code, sub.subject_name,
                       er.desired_section, er.faculty_status, er.admin_status,
                       er.overall_status, er.requested_at,
                       COALESCE(er.faculty_notes, ''), COALESCE(er.admin_notes, '')
                FROM enrollment_requests er
                JOIN students s ON er.student_id = s.student_id
                JOIN subjects sub ON er.subject_id = sub.subject_id
                " + whereClause;
            using MySqlCommand cmd = new(sql, conn);
            bind?.Invoke(cmd);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new EnrollmentRequestItem
                {
                    RequestId = reader.GetInt32(0),
                    StudentId = reader.GetInt32(1),
                    StudentNumber = reader.GetString(2),
                    StudentName = reader.GetString(3),
                    StudentEmail = reader.GetString(4),
                    StudentCourse = reader.GetString(5),
                    StudentYearLevel = reader.GetInt32(6),
                    StudentStatus = reader.GetString(7),
                    SubjectId = reader.GetInt32(8),
                    SubjectCode = reader.GetString(9),
                    SubjectName = reader.GetString(10),
                    DesiredSection = reader.GetString(11),
                    FacultyStatus = reader.GetString(12),
                    AdminStatus = reader.GetString(13),
                    OverallStatus = reader.GetString(14),
                    RequestedAt = reader.GetDateTime(15),
                    FacultyNotes = reader.GetString(16),
                    AdminNotes = reader.GetString(17)
                });
            }

            return items;
        }

        private EnrollmentRequestItem? LoadRequestById(MySqlConnection conn, int requestId)
        {
            string sql = @"
                SELECT er.request_id, er.student_id, s.student_number, s.full_name,
                       COALESCE(s.email, ''), COALESCE(s.course, ''), COALESCE(s.year_level, 0), COALESCE(s.status, 'Unknown'),
                       er.subject_id, sub.subject_code, sub.subject_name,
                       er.desired_section, er.faculty_status, er.admin_status,
                       er.overall_status, er.requested_at,
                       COALESCE(er.faculty_notes, ''), COALESCE(er.admin_notes, '')
                FROM enrollment_requests er
                JOIN students s ON er.student_id = s.student_id
                JOIN subjects sub ON er.subject_id = sub.subject_id
                WHERE er.request_id = @requestId
                LIMIT 1";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@requestId", requestId);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            return new EnrollmentRequestItem
            {
                RequestId = reader.GetInt32(0),
                StudentId = reader.GetInt32(1),
                StudentNumber = reader.GetString(2),
                StudentName = reader.GetString(3),
                StudentEmail = reader.GetString(4),
                StudentCourse = reader.GetString(5),
                StudentYearLevel = reader.GetInt32(6),
                StudentStatus = reader.GetString(7),
                SubjectId = reader.GetInt32(8),
                SubjectCode = reader.GetString(9),
                SubjectName = reader.GetString(10),
                DesiredSection = reader.GetString(11),
                FacultyStatus = reader.GetString(12),
                AdminStatus = reader.GetString(13),
                OverallStatus = reader.GetString(14),
                RequestedAt = reader.GetDateTime(15),
                FacultyNotes = reader.GetString(16),
                AdminNotes = reader.GetString(17)
            };
        }

        private void LoadSectionOptions(MySqlConnection conn, int subjectId)
        {
            SectionOptions.Clear();
            string subjectCode = GetSubjectCode(conn, subjectId);
            foreach (string code in GetSectionCodes(subjectCode))
            {
                int filledSeats = CountSectionSeats(conn, subjectId, code, false);
                int pendingSeats = CountSectionSeats(conn, subjectId, code, true);
                SectionOptions.Add(new RequestSectionOption
                {
                    Code = code,
                    FilledSeats = filledSeats,
                    PendingSeats = pendingSeats
                });
            }
        }

        private int CountSectionSeats(MySqlConnection conn, int subjectId, string sectionCode, bool pendingOnly)
        {
            string sql = pendingOnly
                ? @"
                    SELECT COUNT(*)
                    FROM enrollment_requests
                    WHERE subject_id = @subjectId
                      AND desired_section = @section
                      AND overall_status IN ('Pending Faculty', 'Pending Admin')"
                : @"
                    SELECT COUNT(*)
                    FROM subject_students
                    WHERE subject_id = @subjectId
                      AND section = @section
                      AND is_active = 1";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@section", sectionCode);
            return Convert.ToInt32(cmd.ExecuteScalar());
        }

        private int GetSectionLoad(MySqlConnection conn, int subjectId, string sectionCode)
        {
            return CountSectionSeats(conn, subjectId, sectionCode, false) + CountSectionSeats(conn, subjectId, sectionCode, true);
        }

        private bool SubjectExists(MySqlConnection conn, int subjectId)
        {
            using MySqlCommand cmd = new("SELECT COUNT(*) FROM subjects WHERE subject_id = @subjectId", conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        private string GetSubjectCode(MySqlConnection conn, int subjectId)
        {
            using MySqlCommand cmd = new("SELECT subject_code FROM subjects WHERE subject_id = @subjectId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            object? result = cmd.ExecuteScalar();
            return result?.ToString() ?? "";
        }

        private static string[] GetSectionCodes(string subjectCode)
        {
            string normalizedCode = (subjectCode ?? "").Trim().ToUpperInvariant();
            if (normalizedCode == "DBMWEB1")
            {
                return new[] { "IDA1", "IDA2", "IDA3" };
            }

            string lettersOnly = new string(normalizedCode.Where(char.IsLetter).ToArray());
            if (lettersOnly.Length < 3)
            {
                lettersOnly = (lettersOnly + "GEN").Substring(0, 3);
            }
            else
            {
                lettersOnly = lettersOnly.Substring(0, 3);
            }

            string prefix = lettersOnly.ToUpperInvariant();
            return new[] { $"{prefix}1", $"{prefix}2", $"{prefix}3" };
        }

        private bool IsAlreadyEnrolled(MySqlConnection conn, int studentId, int subjectId)
        {
            using MySqlCommand cmd = new("SELECT COUNT(*) FROM subject_students WHERE student_id = @studentId AND subject_id = @subjectId AND is_active = 1", conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        private bool HasOpenRequest(MySqlConnection conn, int studentId, int subjectId)
        {
            using MySqlCommand cmd = new(@"
                SELECT COUNT(*)
                FROM enrollment_requests
                WHERE student_id = @studentId
                  AND subject_id = @subjectId
                  AND overall_status IN ('Pending Faculty', 'Pending Admin')", conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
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

        private bool EnsureRole(string role)
        {
            return (HttpContext.Session.GetString("UserRole") ?? "") == role;
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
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
