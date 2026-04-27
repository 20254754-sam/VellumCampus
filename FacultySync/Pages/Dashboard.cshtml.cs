using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class DashboardSubjectSummary
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public int StudentCount { get; set; }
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
        public int SelectedSubjectId { get; set; }
        public string SelectedSubjectName { get; set; } = "";
        public int SelectedSubjectPresentCount { get; set; }
        public int SelectedSubjectAbsentCount { get; set; }
        public decimal SelectedSubjectAverageGrade { get; set; }
        public List<DashboardSubjectSummary> SubjectSummaries { get; set; } = new List<DashboardSubjectSummary>();

        public IActionResult OnGet(int? subjectId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserName = HttpContext.Session.GetString("UserName") ?? "";
            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            string userEmail = HttpContext.Session.GetString("UserEmail") ?? "";
            int userId = int.TryParse(HttpContext.Session.GetString("UserId"), out int parsedUserId) ? parsedUserId : 0;

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                EnsureSubjectStudentTable(conn);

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
            }

            return Page();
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

            string recentSql = "SELECT student_id, student_number, full_name, course, year_level, section, status FROM students ORDER BY student_id DESC LIMIT 5";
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
                        Section = reader.IsDBNull(5) ? "" : reader.GetString(5),
                        Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6)
                    });
                }
            }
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
                SELECT DISTINCT s.student_id, s.student_number, s.full_name, s.course, s.year_level, s.section, s.status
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
                    SELECT DISTINCT s.student_id, s.student_number, s.full_name, s.course, s.year_level, s.section, s.status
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
            string profileSql = @"SELECT student_id, student_number, full_name, email, course, year_level, section, status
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
                            Section = reader.IsDBNull(6) ? "" : reader.GetString(6),
                            Status = reader.IsDBNull(7) ? "Active" : reader.GetString(7)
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
                SELECT DISTINCT sub.subject_id, sub.subject_code, sub.subject_name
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
                            SubjectName = reader.GetString(2)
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

            if (StudentSubjects.Count > 0)
            {
                SelectedSubjectId = subjectId.HasValue && StudentSubjects.Any(s => s.SubjectId == subjectId.Value)
                    ? subjectId.Value
                    : StudentSubjects[0].SubjectId;

                Subject? selectedSubject = StudentSubjects.FirstOrDefault(s => s.SubjectId == SelectedSubjectId);
                SelectedSubjectName = selectedSubject?.SubjectCode ?? "";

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

        private void EnsureSubjectStudentTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS subject_students (
                    subject_student_id INT PRIMARY KEY AUTO_INCREMENT,
                    subject_id INT NOT NULL,
                    student_id INT NOT NULL,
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

            string seedSql = @"
                INSERT INTO subject_students (subject_id, student_id, is_active)
                SELECT roster.subject_id, roster.student_id, 1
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
            using (MySqlCommand seedCmd = new MySqlCommand(seedSql, conn))
            {
                seedCmd.ExecuteNonQuery();
            }
        }
    }
}
