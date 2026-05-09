using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages.Grades
{
    public class AddGradeModel : PageModel
    {
        private readonly IConfiguration _config;
        public AddGradeModel(IConfiguration config) { _config = config; }

        public string ErrorMessage { get; set; } = "";
        public Dictionary<int, string> StudentOptions { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, string> SubjectOptions { get; set; } = new Dictionary<int, string>();
        public List<string> SectionOptions { get; set; } = new List<string>();
        public string UserRole { get; set; } = "";
        public int SelectedSubjectId { get; set; }
        public string SelectedSection { get; set; } = "";
        public int SelectedStudentId { get; set; }
        public decimal Prelim { get; set; }
        public decimal Midterm { get; set; }
        public decimal Finals { get; set; }
        public decimal FinalGrade { get; set; }

        public IActionResult OnGet(int? subjectId, string? section, int? studentId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            LoadSelections(subjectId, section, studentId);
            return Page();
        }

        public IActionResult OnPost(int studentId, int subjectId, decimal prelim,
                                    decimal midterm, decimal finals, decimal finalGrade, string? selectedSection)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            SelectedSubjectId = subjectId;
            SelectedSection = selectedSection ?? "";
            SelectedStudentId = studentId;
            Prelim = prelim;
            Midterm = midterm;
            Finals = finals;
            FinalGrade = finalGrade;

            if (studentId == 0 || subjectId == 0)
            {
                ErrorMessage = "Please select a subject, section, and student.";
                LoadSelections(subjectId == 0 ? null : subjectId, SelectedSection, studentId == 0 ? null : studentId);
                return Page();
            }

            string remarks = finalGrade >= 75 ? "Passed" : "Failed";
            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

                if (!CanAccessSubject(conn, subjectId))
                {
                    ErrorMessage = "You can only add grades for your assigned subjects.";
                    LoadSelections(subjectId, SelectedSection, studentId);
                    return Page();
                }

                if (!IsStudentEnrolledInSubjectSection(conn, studentId, subjectId, SelectedSection))
                {
                    ErrorMessage = "Select a student enrolled in the chosen subject and section.";
                    LoadSelections(subjectId, SelectedSection, studentId);
                    return Page();
                }

                string checkSql = "SELECT COUNT(*) FROM grades WHERE student_id = @sid AND subject_id = @subid";
                using (MySqlCommand checkCmd = new MySqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@sid", studentId);
                    checkCmd.Parameters.AddWithValue("@subid", subjectId);
                    int count = Convert.ToInt32(checkCmd.ExecuteScalar());
                    if (count > 0)
                    {
                        ErrorMessage = "A grade record for this student and subject already exists. Use Edit instead.";
                        LoadSelections(subjectId, SelectedSection, studentId);
                        return Page();
                    }
                }

                string sql = "INSERT INTO grades (student_id, subject_id, prelim, midterm, finals, final_grade, remarks) VALUES (@sid, @subid, @prelim, @midterm, @finals, @final, @remarks)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@sid", studentId);
                    cmd.Parameters.AddWithValue("@subid", subjectId);
                    cmd.Parameters.AddWithValue("@prelim", prelim);
                    cmd.Parameters.AddWithValue("@midterm", midterm);
                    cmd.Parameters.AddWithValue("@finals", finals);
                    cmd.Parameters.AddWithValue("@final", finalGrade);
                    cmd.Parameters.AddWithValue("@remarks", remarks);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Grade added successfully.";
            return RedirectToPage("/Grades", new { subjectId, section = SelectedSection });
        }

        private void LoadSelections(int? subjectId, string? section, int? studentId)
        {
            StudentOptions.Clear();
            SubjectOptions.Clear();
            SectionOptions.Clear();

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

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

                if (SubjectOptions.Count == 0)
                {
                    return;
                }

                SelectedSubjectId = ResolveSelectedSubjectId(subjectId);

                string sectionSql = @"
                    SELECT DISTINCT ss.section
                    FROM subject_students ss
                    JOIN students s ON ss.student_id = s.student_id
                    WHERE ss.subject_id = @subjectId
                      AND ss.is_active = 1
                      AND s.status = 'Active'
                      AND ss.section IS NOT NULL
                      AND TRIM(ss.section) <> ''
                    ORDER BY ss.section";
                using (MySqlCommand cmd = new MySqlCommand(sectionSql, conn))
                {
                    cmd.Parameters.AddWithValue("@subjectId", SelectedSubjectId);
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            SectionOptions.Add(reader.GetString(0));
                        }
                    }
                }

                SelectedSection = ResolveSelectedSection(section);

                if (SelectedSubjectId > 0 && !string.IsNullOrWhiteSpace(SelectedSection))
                {
                    string studentSql = @"
                        SELECT s.student_id, s.student_number, s.full_name
                        FROM subject_students ss
                        JOIN students s ON ss.student_id = s.student_id
                        WHERE ss.subject_id = @subjectId
                          AND ss.is_active = 1
                          AND s.status = 'Active'
                          AND ss.section = @section
                          AND NOT EXISTS (
                              SELECT 1
                              FROM grades g
                              WHERE g.student_id = s.student_id
                                AND g.subject_id = @subjectId
                          )
                        ORDER BY s.full_name";
                    using (MySqlCommand cmd = new MySqlCommand(studentSql, conn))
                    using (var reader = LoadStudents(cmd, SelectedSubjectId, SelectedSection))
                    {
                        while (reader.Read())
                        {
                            StudentOptions.Add(reader.GetInt32(0), $"{reader.GetString(1)} - {reader.GetString(2)}");
                        }
                    }
                }
            }

            if (studentId.HasValue && StudentOptions.ContainsKey(studentId.Value))
            {
                SelectedStudentId = studentId.Value;
            }
        }

        private MySqlDataReader LoadStudents(MySqlCommand cmd, int subjectId, string section)
        {
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@section", section);
            return cmd.ExecuteReader();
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

        private bool IsStudentEnrolledInSubjectSection(MySqlConnection conn, int studentId, int subjectId, string section)
        {
            string sql = @"
                SELECT COUNT(*)
                FROM subject_students ss
                WHERE ss.student_id = @studentId
                  AND ss.subject_id = @subjectId
                  AND ss.is_active = 1
                  AND (@section = '' OR ss.section = @section)";
            using (MySqlCommand cmd = new MySqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("@studentId", studentId);
                cmd.Parameters.AddWithValue("@subjectId", subjectId);
                cmd.Parameters.AddWithValue("@section", section ?? "");
                return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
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
