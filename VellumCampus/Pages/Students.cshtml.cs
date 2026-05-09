using VellumCampus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
{
    public class SubjectAttendanceStatus
    {
        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Status { get; set; } = "No Record";
    }

    public class SubjectStudentGroup
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public List<Student> Students { get; set; } = new();
        public List<Student> AvailableStudentsToAdd { get; set; } = new();
        public List<DateTime> AttendanceDates { get; set; } = new();
        public List<SubjectAttendanceStatus> AttendanceStatuses { get; set; } = new();
        public List<string> Sections { get; set; } = new();
        public string SelectedSection { get; set; } = "";
        public string AssignedSectionForNewStudent { get; set; } = "";
        public DateTime SelectedAttendanceDate { get; set; } = DateTime.Today;
        public int? SelectedStudentIdForAttendance { get; set; }
        public string SelectedStatusForAttendance { get; set; } = "Present";
        public int PresentCount => AttendanceStatuses.Count(x => x.Status == "Present");
        public int AbsentCount => AttendanceStatuses.Count(x => x.Status == "Absent");
        public int LateCount => AttendanceStatuses.Count(x => x.Status == "Late");
        public int ExcusedCount => AttendanceStatuses.Count(x => x.Status == "Excused");
        public int UnmarkedCount => AttendanceStatuses.Count(x => x.Status == "No Record");
    }

    public class StudentsModel : PageModel
    {
        private readonly IConfiguration _config;

        public StudentsModel(IConfiguration config)
        {
            _config = config;
        }

        public List<Student> StudentList { get; set; } = new();
        public List<SubjectStudentGroup> SubjectGroups { get; set; } = new();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public string UserRole { get; set; } = "";
        public int? SelectedSubjectId { get; set; }
        public DateTime SelectedAttendanceDate { get; set; } = DateTime.Today;
        public bool CanEditStudents => UserRole == "Admin";
        public bool IsFacultyView => UserRole == "Faculty";
        public SubjectStudentGroup? SelectedSubjectGroup => SubjectGroups.FirstOrDefault(g => g.SubjectId == SelectedSubjectId);

        public IActionResult OnGet(int? subjectId, DateTime? attendanceDate, string? section)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanViewStudents())
            {
                return RedirectToPage("/Dashboard");
            }

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);
                LoadSubjectGroups(conn);

                if (subjectId.HasValue && SubjectGroups.Any(g => g.SubjectId == subjectId.Value))
                {
                    SelectedSubjectId = subjectId.Value;
                    if (IsFacultyView)
                    {
                        SelectedAttendanceDate = ResolveSelectedAttendanceDate(conn, SelectedSubjectId.Value, attendanceDate);
                        LoadFacultySubjectDetails(conn, SelectedSubjectId.Value, SelectedAttendanceDate, section);
                    }
                }
            }

            StudentList = SubjectGroups.SelectMany(g => g.Students).DistinctBy(s => s.StudentId).ToList();
            return Page();
        }

        public IActionResult OnPostAddStudentToSubject(int subjectId, int studentId, string assignedSection, DateTime? attendanceDate, string? section)
        {
            if (!EnsureFacultySession())
            {
                return RedirectToPage("/Dashboard");
            }

            if (studentId == 0)
            {
                TempData["ErrorMessage"] = "Select a student to add to the subject.";
                return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
            }

            if (string.IsNullOrWhiteSpace(assignedSection))
            {
                TempData["ErrorMessage"] = "Enter the section for this subject enrollment.";
                return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

                if (!CanAccessSubject(conn, subjectId))
                {
                    return RedirectToPage("/Dashboard");
                }

                string sql = @"
                    INSERT INTO subject_students (subject_id, student_id, section, is_active)
                    VALUES (@subjectId, @studentId, @section, 1)
                    ON DUPLICATE KEY UPDATE section = @section, is_active = 1";
                using MySqlCommand cmd = new(sql, conn);
                cmd.Parameters.AddWithValue("@subjectId", subjectId);
                cmd.Parameters.AddWithValue("@studentId", studentId);
                cmd.Parameters.AddWithValue("@section", assignedSection.Trim());
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Student added to the subject.";
            return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
        }

        public IActionResult OnPostSaveAttendance(int subjectId, List<int>? studentIds, DateTime attendanceDate, string status, string? section)
        {
            if (!EnsureFacultySession())
            {
                return RedirectToPage("/Dashboard");
            }

            List<int> selectedStudentIds = (studentIds ?? new List<int>())
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (selectedStudentIds.Count == 0)
            {
                TempData["ErrorMessage"] = "Select at least one enrolled student from this subject.";
                return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
            }

            if (!IsAllowedAttendanceStatus(status))
            {
                TempData["ErrorMessage"] = "Choose a valid attendance status.";
                return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

                if (!CanAccessSubject(conn, subjectId))
                {
                    return RedirectToPage("/Dashboard");
                }

                if (selectedStudentIds.Any(studentId => !IsStudentEnrolledInSubject(conn, subjectId, studentId)))
                {
                    TempData["ErrorMessage"] = "Only enrolled students can be marked for this subject.";
                    return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
                }

                foreach (int studentId in selectedStudentIds)
                {
                    UpsertAttendanceRecord(conn, subjectId, studentId, attendanceDate.Date, status);
                }
            }

            TempData["SuccessMessage"] = $"Attendance saved for {selectedStudentIds.Count} student(s).";
            return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
        }

        public IActionResult OnPostDropStudentFromSubject(int subjectId, int studentId, DateTime? attendanceDate, string? section)
        {
            if (!EnsureFacultySession())
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

                if (!CanAccessSubject(conn, subjectId))
                {
                    return RedirectToPage("/Dashboard");
                }

                string sql = @"
                    UPDATE subject_students
                    SET is_active = 0
                    WHERE subject_id = @subjectId
                      AND student_id = @studentId";
                using MySqlCommand cmd = new(sql, conn);
                cmd.Parameters.AddWithValue("@subjectId", subjectId);
                cmd.Parameters.AddWithValue("@studentId", studentId);
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Student dropped from the subject.";
            return RedirectToPage(new { subjectId, attendanceDate = ToRouteDate(attendanceDate), section });
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Admin")
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new(connString))
            {
                conn.Open();
                string sql = "DELETE FROM students WHERE student_id = @id";
                using MySqlCommand cmd = new(sql, conn);
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }

            TempData["SuccessMessage"] = "Student deleted successfully.";
            return RedirectToPage("/Students");
        }

        private void LoadSubjectGroups(MySqlConnection conn)
        {
            SubjectGroups.Clear();

            string sql = @"
                SELECT sub.subject_id, sub.subject_code, sub.subject_name,
                       s.student_id, s.student_number, s.full_name, s.email, s.course, s.year_level, ss.section, s.status
                FROM subjects sub
                LEFT JOIN subject_students ss
                    ON sub.subject_id = ss.subject_id
                   AND ss.is_active = 1
                LEFT JOIN students s
                    ON ss.student_id = s.student_id
                WHERE (@isAdmin = 1 OR sub.faculty_id = @facultyId)
                ORDER BY sub.subject_code, s.full_name";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
            cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int subjectId = reader.GetInt32(0);
                SubjectStudentGroup? group = SubjectGroups.FirstOrDefault(g => g.SubjectId == subjectId);
                if (group == null)
                {
                    group = new SubjectStudentGroup
                    {
                        SubjectId = subjectId,
                        SubjectCode = reader.GetString(1),
                        SubjectName = reader.GetString(2)
                    };
                    SubjectGroups.Add(group);
                }

                if (!reader.IsDBNull(3))
                {
                    group.Students.Add(new Student
                    {
                        StudentId = reader.GetInt32(3),
                        StudentNumber = reader.GetString(4),
                        FullName = reader.GetString(5),
                        Email = reader.IsDBNull(6) ? "" : reader.GetString(6),
                        Course = reader.IsDBNull(7) ? "" : reader.GetString(7),
                        YearLevel = reader.IsDBNull(8) ? 1 : reader.GetInt32(8),
                        Section = reader.IsDBNull(9) ? "" : reader.GetString(9),
                        Status = reader.IsDBNull(10) ? "Active" : reader.GetString(10)
                    });
                }
            }
        }

        private void LoadFacultySubjectDetails(MySqlConnection conn, int subjectId, DateTime attendanceDate, string? section)
        {
            SubjectStudentGroup? group = SubjectGroups.FirstOrDefault(g => g.SubjectId == subjectId);
            if (group == null)
            {
                return;
            }

            group.Sections = group.Students
                .Select(s => s.Section?.Trim() ?? "")
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(s => s)
                .ToList();
            group.SelectedSection = ResolveSelectedSection(group, section);
            if (!string.IsNullOrWhiteSpace(group.SelectedSection))
            {
                group.Students = group.Students
                    .Where(s => string.Equals(s.Section, group.SelectedSection, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            group.AttendanceDates = LoadAttendanceDates(conn, subjectId);
            group.SelectedAttendanceDate = attendanceDate.Date;
            group.AssignedSectionForNewStudent = string.IsNullOrWhiteSpace(group.SelectedSection) ? "" : group.SelectedSection;
            group.AvailableStudentsToAdd = LoadAvailableStudents(conn, subjectId);
            group.AttendanceStatuses = LoadAttendanceStatuses(conn, subjectId, attendanceDate.Date, group.SelectedSection);
            group.SelectedStatusForAttendance = "Present";
        }

        private List<DateTime> LoadAttendanceDates(MySqlConnection conn, int subjectId)
        {
            List<DateTime> dates = new();
            string sql = @"
                SELECT DISTINCT attendance_date
                FROM attendance
                WHERE subject_id = @subjectId
                ORDER BY attendance_date DESC";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                dates.Add(reader.GetDateTime(0).Date);
            }

            return dates;
        }

        private List<Student> LoadAvailableStudents(MySqlConnection conn, int subjectId)
        {
            List<Student> students = new();
            string sql = @"
                SELECT s.student_id, s.student_number, s.full_name, s.email, s.course, s.year_level, s.status
                FROM students s
                WHERE s.status = 'Active'
                  AND NOT EXISTS (
                      SELECT 1
                      FROM subject_students ss
                      WHERE ss.student_id = s.student_id
                        AND ss.subject_id = @subjectId
                        AND ss.is_active = 1
                  )
                ORDER BY s.full_name";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                students.Add(new Student
                {
                    StudentId = reader.GetInt32(0),
                    StudentNumber = reader.GetString(1),
                    FullName = reader.GetString(2),
                    Email = reader.IsDBNull(3) ? "" : reader.GetString(3),
                    Course = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    YearLevel = reader.IsDBNull(5) ? 1 : reader.GetInt32(5),
                    Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6)
                });
            }

            return students;
        }

        private List<SubjectAttendanceStatus> LoadAttendanceStatuses(MySqlConnection conn, int subjectId, DateTime attendanceDate, string? section)
        {
            List<SubjectAttendanceStatus> items = new();
            string sql = @"
                SELECT s.student_id, s.student_number, s.full_name,
                       COALESCE(a.status, 'No Record') AS attendance_status
                FROM subject_students ss
                JOIN students s ON ss.student_id = s.student_id
                LEFT JOIN attendance a
                    ON a.subject_id = ss.subject_id
                   AND a.student_id = ss.student_id
                   AND a.attendance_date = @attendanceDate
                WHERE ss.subject_id = @subjectId
                  AND ss.is_active = 1
                  AND (@section = '' OR ss.section = @section)
                ORDER BY s.full_name";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@attendanceDate", attendanceDate.Date);
            cmd.Parameters.AddWithValue("@section", section ?? "");

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new SubjectAttendanceStatus
                {
                    StudentId = reader.GetInt32(0),
                    StudentNumber = reader.GetString(1),
                    FullName = reader.GetString(2),
                    Status = reader.GetString(3)
                });
            }

            return items;
        }

        private DateTime ResolveSelectedAttendanceDate(MySqlConnection conn, int subjectId, DateTime? requestedDate)
        {
            if (requestedDate.HasValue)
            {
                return requestedDate.Value.Date;
            }

            string sql = @"
                SELECT attendance_date
                FROM attendance
                WHERE subject_id = @subjectId
                ORDER BY attendance_date DESC
                LIMIT 1";

            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            object? result = cmd.ExecuteScalar();

            return result == null || result == DBNull.Value
                ? DateTime.Today
                : Convert.ToDateTime(result).Date;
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
            using (MySqlCommand createCmd = new(createSql, conn))
            {
                createCmd.ExecuteNonQuery();
            }

            string addSectionColumnSql = @"
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'subject_students'
                  AND COLUMN_NAME = 'section'";
            bool hasSectionColumn;
            using (MySqlCommand checkCmd = new(addSectionColumnSql, conn))
            {
                hasSectionColumn = Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;
            }

            if (!hasSectionColumn)
            {
                using MySqlCommand alterCmd = new("ALTER TABLE subject_students ADD COLUMN section VARCHAR(50) NOT NULL DEFAULT '' AFTER student_id", conn);
                alterCmd.ExecuteNonQuery();
            }

            string studentSectionExistsSql = @"
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'students'
                  AND COLUMN_NAME = 'section'";
            bool hasLegacyStudentSection;
            using (MySqlCommand checkCmd = new(studentSectionExistsSql, conn))
            {
                hasLegacyStudentSection = Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;
            }

            string seedSql = hasLegacyStudentSection
                ? @"
                    INSERT INTO subject_students (subject_id, student_id, section, is_active)
                    SELECT roster.subject_id, roster.student_id,
                           COALESCE(NULLIF(TRIM(roster.section), ''), ''),
                           1
                    FROM (
                        SELECT DISTINCT g.subject_id, g.student_id, s.section
                        FROM grades g
                        JOIN students s ON g.student_id = s.student_id
                        UNION
                        SELECT DISTINCT a.subject_id, a.student_id, s.section
                        FROM attendance a
                        JOIN students s ON a.student_id = s.student_id
                    ) roster
                    LEFT JOIN subject_students ss
                        ON ss.subject_id = roster.subject_id
                       AND ss.student_id = roster.student_id
                    WHERE ss.subject_student_id IS NULL"
                : @"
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

            if (hasLegacyStudentSection)
            {
                string backfillSql = @"
                    UPDATE subject_students ss
                    JOIN students s ON ss.student_id = s.student_id
                    SET ss.section = COALESCE(NULLIF(TRIM(s.section), ''), ss.section)
                    WHERE (ss.section IS NULL OR TRIM(ss.section) = '')";
                using MySqlCommand backfillCmd = new(backfillSql, conn);
                backfillCmd.ExecuteNonQuery();
            }
        }

        private bool CanAccessSubject(MySqlConnection conn, int subjectId)
        {
            string sql = "SELECT COUNT(*) FROM subjects WHERE subject_id = @subjectId AND faculty_id = @facultyId";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        private bool IsStudentEnrolledInSubject(MySqlConnection conn, int subjectId, int studentId)
        {
            string sql = @"
                SELECT COUNT(*)
                FROM subject_students
                WHERE subject_id = @subjectId
                  AND student_id = @studentId
                  AND is_active = 1";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        private void UpsertAttendanceRecord(MySqlConnection conn, int subjectId, int studentId, DateTime attendanceDate, string status)
        {
            string updateSql = @"
                UPDATE attendance
                SET status = @status
                WHERE subject_id = @subjectId
                  AND student_id = @studentId
                  AND attendance_date = @attendanceDate";
            using MySqlCommand updateCmd = new(updateSql, conn);
            updateCmd.Parameters.AddWithValue("@status", status);
            updateCmd.Parameters.AddWithValue("@subjectId", subjectId);
            updateCmd.Parameters.AddWithValue("@studentId", studentId);
            updateCmd.Parameters.AddWithValue("@attendanceDate", attendanceDate);

            if (updateCmd.ExecuteNonQuery() == 0)
            {
                string insertSql = @"
                    INSERT INTO attendance (student_id, subject_id, attendance_date, status)
                    VALUES (@studentId, @subjectId, @attendanceDate, @status)";
                using MySqlCommand insertCmd = new(insertSql, conn);
                insertCmd.Parameters.AddWithValue("@studentId", studentId);
                insertCmd.Parameters.AddWithValue("@subjectId", subjectId);
                insertCmd.Parameters.AddWithValue("@attendanceDate", attendanceDate);
                insertCmd.Parameters.AddWithValue("@status", status);
                insertCmd.ExecuteNonQuery();
            }
        }

        private static bool IsAllowedAttendanceStatus(string? status)
        {
            return status == "Present" || status == "Absent" || status == "Late" || status == "Excused";
        }

        private static string ResolveSelectedSection(SubjectStudentGroup group, string? requestedSection)
        {
            if (!string.IsNullOrWhiteSpace(requestedSection) &&
                group.Sections.Any(s => string.Equals(s, requestedSection, StringComparison.OrdinalIgnoreCase)))
            {
                return group.Sections.First(s => string.Equals(s, requestedSection, StringComparison.OrdinalIgnoreCase));
            }

            return group.Sections.FirstOrDefault() ?? "";
        }

        private bool CanViewStudents()
        {
            return UserRole == "Admin" || UserRole == "Faculty";
        }

        private bool EnsureFacultySession()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return false;
            }

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            return UserRole == "Faculty";
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }

        private static string? ToRouteDate(DateTime? attendanceDate)
        {
            return attendanceDate?.ToString("yyyy-MM-dd");
        }
    }
}
