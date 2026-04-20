using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace FacultySync.Pages.Grades
{
    public class AddGradeModel : PageModel
    {
        private readonly IConfiguration _config;
        public AddGradeModel(IConfiguration config) { _config = config; }

        public string ErrorMessage { get; set; } = "";
        public Dictionary<int, string> StudentOptions { get; set; } = new Dictionary<int, string>();
        public Dictionary<int, string> SubjectOptions { get; set; } = new Dictionary<int, string>();

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            LoadDropdowns();
            return Page();
        }

        public IActionResult OnPost(int studentId, int subjectId, decimal prelim,
                                    decimal midterm, decimal finals, decimal finalGrade)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (studentId == 0 || subjectId == 0)
            {
                ErrorMessage = "Please select a student and subject.";
                LoadDropdowns();
                return Page();
            }

            string remarks = finalGrade >= 75 ? "Passed" : "Failed";
            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string checkSql = "SELECT COUNT(*) FROM grades WHERE student_id = @sid AND subject_id = @subid";
                using (MySqlCommand checkCmd = new MySqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@sid", studentId);
                    checkCmd.Parameters.AddWithValue("@subid", subjectId);
                    int count = Convert.ToInt32(checkCmd.ExecuteScalar());
                    if (count > 0)
                    {
                        ErrorMessage = "A grade record for this student and subject already exists. Use Edit instead.";
                        LoadDropdowns();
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
            return RedirectToPage("/Grades");
        }

        private void LoadDropdowns()
        {
            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string studentSql = "SELECT student_id, student_number, full_name FROM students WHERE status = 'Active' ORDER BY full_name";
                using (MySqlCommand cmd = new MySqlCommand(studentSql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            StudentOptions.Add(reader.GetInt32(0), $"{reader.GetString(1)} - {reader.GetString(2)}");
                    }
                }

                string subjectSql = "SELECT subject_id, subject_code, subject_name FROM subjects ORDER BY subject_code";
                using (MySqlCommand cmd = new MySqlCommand(subjectSql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                            SubjectOptions.Add(reader.GetInt32(0), $"{reader.GetString(1)} - {reader.GetString(2)}");
                    }
                }
            }
        }
    }
}
