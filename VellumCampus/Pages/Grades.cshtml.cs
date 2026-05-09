using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using VellumCampus.Models;

namespace VellumCampus.Pages
{
    public class GradesModel : PageModel
    {
        private readonly IConfiguration _config;
        public GradesModel(IConfiguration config) { _config = config; }

        public List<Grade> GradeList { get; set; } = new List<Grade>();
        public Dictionary<int, string> SubjectOptions { get; set; } = new Dictionary<int, string>();
        public List<string> SectionOptions { get; set; } = new List<string>();
        public string SuccessMessage { get; set; } = "";
        public string UserRole { get; set; } = "";
        public int SelectedSubjectId { get; set; }
        public string SelectedSection { get; set; } = "";

        public IActionResult OnGet(int? subjectId, string? section)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);
                LoadSubjectOptions(conn);

                if (SubjectOptions.Count > 0)
                {
                    SelectedSubjectId = ResolveSelectedSubjectId(subjectId);
                    LoadSectionOptions(conn, SelectedSubjectId);
                    SelectedSection = ResolveSelectedSection(section);
                    LoadGrades(conn);
                }
            }
            return Page();
        }

        public IActionResult OnPostDelete(int id, int selectedSubjectId, string? selectedSection)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = @"
                    DELETE g
                    FROM grades g
                    JOIN subjects sub ON g.subject_id = sub.subject_id
                    WHERE g.grade_id = @id
                      AND (@isAdmin = 1 OR sub.faculty_id = @facultyId)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                    cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Grade record deleted.";
            return RedirectToPage("/Grades", new { subjectId = selectedSubjectId, section = selectedSection ?? "" });
        }

        private void LoadGrades(MySqlConnection conn)
        {
            GradeList.Clear();

            string sql = @"
                SELECT g.grade_id, g.student_id, s.student_number, s.full_name,
                       g.subject_id, sub.subject_code, sub.subject_name,
                       g.prelim, g.midterm, g.finals, g.final_grade, g.remarks
                FROM grades g
                JOIN students s ON g.student_id = s.student_id
                JOIN subjects sub ON g.subject_id = sub.subject_id
                LEFT JOIN subject_students ss
                    ON ss.subject_id = g.subject_id
                   AND ss.student_id = g.student_id
                   AND ss.is_active = 1
                WHERE (@isAdmin = 1 OR sub.faculty_id = @facultyId)
                  AND g.subject_id = @subjectId
                  AND (@section = '' OR ss.section = @section)
                ORDER BY s.full_name";
            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                cmd.Parameters.AddWithValue("@subjectId", SelectedSubjectId);
                cmd.Parameters.AddWithValue("@section", SelectedSection);

                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        GradeList.Add(new Grade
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
        }

        private void LoadSubjectOptions(MySqlConnection conn)
        {
            SubjectOptions.Clear();

            string sql = UserRole == "Admin"
                ? "SELECT subject_id, subject_code, subject_name FROM subjects ORDER BY subject_code"
                : "SELECT subject_id, subject_code, subject_name FROM subjects WHERE faculty_id = @facultyId ORDER BY subject_code";

            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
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
        }

        private void LoadSectionOptions(MySqlConnection conn, int subjectId)
        {
            SectionOptions.Clear();

            string sql = @"
                SELECT DISTINCT ss.section
                FROM subject_students ss
                WHERE ss.subject_id = @subjectId
                  AND ss.is_active = 1
                  AND ss.section IS NOT NULL
                  AND TRIM(ss.section) <> ''
                ORDER BY ss.section";

            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@subjectId", subjectId);
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        SectionOptions.Add(reader.GetString(0));
                    }
                }
            }
        }

        private int ResolveSelectedSubjectId(int? requestedSubjectId)
        {
            if (requestedSubjectId.HasValue && SubjectOptions.ContainsKey(requestedSubjectId.Value))
            {
                return requestedSubjectId.Value;
            }

            return SubjectOptions.Keys.First();
        }

        private string ResolveSelectedSection(string? requestedSection)
        {
            if (!string.IsNullOrWhiteSpace(requestedSection) &&
                SectionOptions.Any(s => string.Equals(s, requestedSection, StringComparison.OrdinalIgnoreCase)))
            {
                return SectionOptions.First(s => string.Equals(s, requestedSection, StringComparison.OrdinalIgnoreCase));
            }

            return SectionOptions.FirstOrDefault() ?? "";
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

        private bool CanManageGrades()
        {
            return UserRole == "Admin" || UserRole == "Faculty";
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }
    }
}
