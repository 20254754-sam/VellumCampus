using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using VellumCampus.Models;

namespace VellumCampus.Pages
{
    public class AttendancePageModel : PageModel
    {
        private readonly IConfiguration _config;

        public AttendancePageModel(IConfiguration config)
        {
            _config = config;
        }

        public List<AttendanceDisplay> AttendanceList { get; set; } = new List<AttendanceDisplay>();
        public Dictionary<int, string> StudentOptions { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, string> SubjectOptions { get; set; } = new Dictionary<int, string>();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public string UserRole { get; set; } = "";
        public int SelectedSubjectId { get; set; }

        public IActionResult OnGet(int? subjectId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageAttendance())
                return RedirectToPage("/Dashboard");

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            SelectedSubjectId = subjectId ?? 0;
            LoadAttendance();
            LoadDropdowns(SelectedSubjectId);
            return Page();
        }

        public IActionResult OnPostSaveAttendance(int studentId, int subjectId, DateTime attendanceDate, string status)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageAttendance())
                return RedirectToPage("/Dashboard");

            if (studentId == 0 || subjectId == 0)
            {
                ErrorMessage = "Please select both a student and a subject.";
                LoadAttendance();
                SelectedSubjectId = subjectId;
                LoadDropdowns(subjectId);
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                if (!CanAccessSubject(conn, subjectId))
                {
                    ErrorMessage = "You can only record attendance for your assigned subjects.";
                    LoadAttendance();
                    SelectedSubjectId = subjectId;
                    LoadDropdowns(subjectId);
                    return Page();
                }

                if (!IsStudentEnrolledInSubject(conn, subjectId, studentId))
                {
                    ErrorMessage = "Only enrolled students can be marked for this subject.";
                    LoadAttendance();
                    SelectedSubjectId = subjectId;
                    LoadDropdowns(subjectId);
                    return Page();
                }

                if (!IsAllowedAttendanceStatus(status))
                {
                    ErrorMessage = "Choose a valid attendance status.";
                    LoadAttendance();
                    SelectedSubjectId = subjectId;
                    LoadDropdowns(subjectId);
                    return Page();
                }

                UpsertAttendanceRecord(conn, studentId, subjectId, attendanceDate == default ? DateTime.Today : attendanceDate.Date, status);
            }

            TempData["SuccessMessage"] = "Attendance saved successfully.";
            return RedirectToPage(new { subjectId });
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageAttendance())
                return RedirectToPage("/Dashboard");

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = @"
                    DELETE a
                    FROM attendance a
                    JOIN subjects sub ON a.subject_id = sub.subject_id
                    WHERE a.attendance_id = @id
                      AND (@isAdmin = 1 OR sub.faculty_id = @facultyId)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                    cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Attendance record deleted.";
            return RedirectToPage();
        }

        private void LoadAttendance()
        {
            AttendanceList.Clear();

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = @"
                    SELECT a.attendance_id, a.student_id, s.student_number, s.full_name,
                           a.subject_id, sub.subject_code, sub.subject_name,
                           a.status, a.attendance_date
                    FROM attendance a
                    JOIN students s ON a.student_id = s.student_id
                    JOIN subjects sub ON a.subject_id = sub.subject_id
                    WHERE (@isAdmin = 1 OR sub.faculty_id = @facultyId)
                    ORDER BY a.attendance_date DESC, s.full_name ASC";

                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                    cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            AttendanceList.Add(new AttendanceDisplay
                            {
                                Id = reader.GetInt32(0),
                                StudentId = reader.GetInt32(1),
                                StudentNumber = reader.GetString(2),
                                StudentName = reader.GetString(3),
                                SubjectId = reader.GetInt32(4),
                                SubjectCode = reader.GetString(5),
                                SubjectName = reader.GetString(6),
                                Status = reader.GetString(7),
                                Date = reader.GetDateTime(8)
                            });
                        }
                    }
                }
            }
        }

        private void LoadDropdowns(int subjectId = 0)
        {
            StudentOptions.Clear();
            SubjectOptions.Clear();

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string subjectSql = UserRole == "Admin"
                    ? "SELECT subject_id, subject_code, subject_name FROM subjects ORDER BY subject_code"
                    : "SELECT subject_id, subject_code, subject_name FROM subjects WHERE faculty_id = @facultyId ORDER BY subject_code";
                using (MySqlCommand cmd = new MySqlCommand(subjectSql, conn))
                {
                    if (UserRole != "Admin")
                    {
                        cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                    }

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            SubjectOptions.Add(reader.GetInt32(0), $"{reader.GetString(1)} - {reader.GetString(2)}");
                        }
                    }
                }

                if (subjectId > 0)
                {
                    string studentSql = @"
                        SELECT s.student_id, s.student_number, s.full_name
                        FROM subject_students ss
                        JOIN students s ON ss.student_id = s.student_id
                        WHERE ss.subject_id = @subjectId
                          AND ss.is_active = 1
                          AND s.status = 'Active'
                        ORDER BY s.full_name";
                    using MySqlCommand cmd = new(studentSql, conn);
                    cmd.Parameters.AddWithValue("@subjectId", subjectId);
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        StudentOptions.Add(reader.GetInt32(0), $"{reader.GetString(1)} - {reader.GetString(2)}");
                    }
                }
            }
        }

        private bool CanAccessSubject(MySqlConnection conn, int subjectId)
        {
            if (UserRole == "Admin")
            {
                return true;
            }

            string sql = "SELECT COUNT(*) FROM subjects WHERE subject_id = @subjectId AND faculty_id = @facultyId";
            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@subjectId", subjectId);
                cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
            }
        }

        private bool CanManageAttendance()
        {
            return UserRole == "Admin" || UserRole == "Faculty";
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

        private void UpsertAttendanceRecord(MySqlConnection conn, int studentId, int subjectId, DateTime attendanceDate, string status)
        {
            string updateSql = @"
                UPDATE attendance
                SET status = @status
                WHERE student_id = @studentId
                  AND subject_id = @subjectId
                  AND attendance_date = @attendanceDate";
            using MySqlCommand updateCmd = new(updateSql, conn);
            updateCmd.Parameters.AddWithValue("@status", status);
            updateCmd.Parameters.AddWithValue("@studentId", studentId);
            updateCmd.Parameters.AddWithValue("@subjectId", subjectId);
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

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }
    }
}
