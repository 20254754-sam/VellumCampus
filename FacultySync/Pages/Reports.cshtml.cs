using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class AbsenceSummaryItem
    {
        public string StudentNumber { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public int AbsenceCount { get; set; }
    }

    public class ReportsModel : PageModel
    {
        private readonly IConfiguration _config;
        public ReportsModel(IConfiguration config) { _config = config; }

        public int PassedCount { get; set; }
        public int FailedCount { get; set; }
        public decimal ClassAverage { get; set; }
        public int HighAbsenceCount { get; set; }
        public List<Grade> GradeReport { get; set; } = new List<Grade>();
        public List<AbsenceSummaryItem> AbsenceSummary { get; set; } = new List<AbsenceSummaryItem>();

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string passedSql = "SELECT COUNT(*) FROM grades WHERE remarks = 'Passed'";
                using (MySqlCommand cmd = new MySqlCommand(passedSql, conn))
                    PassedCount = Convert.ToInt32(cmd.ExecuteScalar());

                string failedSql = "SELECT COUNT(*) FROM grades WHERE remarks = 'Failed'";
                using (MySqlCommand cmd = new MySqlCommand(failedSql, conn))
                    FailedCount = Convert.ToInt32(cmd.ExecuteScalar());

                string avgSql = "SELECT COALESCE(AVG(final_grade), 0) FROM grades WHERE final_grade > 0";
                using (MySqlCommand cmd = new MySqlCommand(avgSql, conn))
                    ClassAverage = Convert.ToDecimal(cmd.ExecuteScalar());

                string highAbsSql = @"
                    SELECT COUNT(*) FROM (
                        SELECT student_id, subject_id
                        FROM attendance
                        WHERE status = 'Absent'
                        GROUP BY student_id, subject_id
                        HAVING COUNT(*) >= 3
                    ) as at_risk";
                using (MySqlCommand cmd = new MySqlCommand(highAbsSql, conn))
                    HighAbsenceCount = Convert.ToInt32(cmd.ExecuteScalar());

                string gradeSql = @"
                    SELECT g.grade_id, g.student_id, s.student_number, s.full_name,
                           g.subject_id, sub.subject_code, sub.subject_name,
                           g.prelim, g.midterm, g.finals, g.final_grade, g.remarks
                    FROM grades g
                    JOIN students s ON g.student_id = s.student_id
                    JOIN subjects sub ON g.subject_id = sub.subject_id
                    ORDER BY s.full_name, sub.subject_code";

                using (MySqlCommand cmd = new MySqlCommand(gradeSql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            GradeReport.Add(new Grade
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

                string absSql = @"
                    SELECT s.student_number, s.full_name, sub.subject_name,
                           COUNT(*) as absence_count
                    FROM attendance a
                    JOIN students s ON a.student_id = s.student_id
                    JOIN subjects sub ON a.subject_id = sub.subject_id
                    WHERE a.status = 'Absent'
                    GROUP BY s.student_id, s.student_number, s.full_name, sub.subject_id, sub.subject_name
                    HAVING COUNT(*) >= 3
                    ORDER BY absence_count DESC";

                using (MySqlCommand cmd = new MySqlCommand(absSql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            AbsenceSummary.Add(new AbsenceSummaryItem
                            {
                                StudentNumber = reader.GetString(0),
                                StudentName = reader.GetString(1),
                                SubjectName = reader.GetString(2),
                                AbsenceCount = reader.GetInt32(3)
                            });
                        }
                    }
                }
            }

            return Page();
        }
    }
}
