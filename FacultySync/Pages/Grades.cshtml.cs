using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class GradesModel : PageModel
    {
        private readonly IConfiguration _config;
        public GradesModel(IConfiguration config) { _config = config; }

        public List<Grade> GradeList { get; set; } = new List<Grade>();
        public string SuccessMessage { get; set; } = "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = @"
                    SELECT g.grade_id, g.student_id, s.student_number, s.full_name,
                           g.subject_id, sub.subject_code, sub.subject_name,
                           g.prelim, g.midterm, g.finals, g.final_grade, g.remarks
                    FROM grades g
                    JOIN students s ON g.student_id = s.student_id
                    JOIN subjects sub ON g.subject_id = sub.subject_id
                    ORDER BY s.full_name";

                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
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
            return Page();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "DELETE FROM grades WHERE grade_id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Grade record deleted.";
            return RedirectToPage("/Grades");
        }
    }
}
