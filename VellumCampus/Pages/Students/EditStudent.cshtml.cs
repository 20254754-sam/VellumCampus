using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VellumCampus.Infrastructure;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages.Students
{
    public class EditStudentModel : PageModel
    {
        private readonly IConfiguration _config;
        public EditStudentModel(IConfiguration config) { _config = config; }

        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Course { get; set; } = "";
        public int YearLevel { get; set; }
        public string Status { get; set; } = "Active";
        public string ErrorMessage { get; set; } = "";
        public IReadOnlyList<CourseOption> CourseOptions => CourseCatalog.Options;

        public IActionResult OnGet(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "SELECT student_id, student_number, full_name, email, course, year_level, status FROM students WHERE student_id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            StudentId = reader.GetInt32(0);
                            StudentNumber = reader.GetString(1);
                            FullName = reader.GetString(2);
                            Email = reader.IsDBNull(3) ? "" : reader.GetString(3);
                            Course = reader.IsDBNull(4) ? "" : CourseCatalog.Normalize(reader.GetString(4)) ?? reader.GetString(4);
                            YearLevel = reader.IsDBNull(5) ? 1 : reader.GetInt32(5);
                            Status = reader.IsDBNull(6) ? "Active" : reader.GetString(6);
                        }
                        else
                        {
                            return RedirectToPage("/Students");
                        }
                    }
                }
            }
            return Page();
        }

        public IActionResult OnPost(int studentId, string studentNumber, string fullName,
                                    string email, string course, int yearLevel, string status)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            Course = CourseCatalog.Normalize(course) ?? "";

            if (string.IsNullOrEmpty(studentNumber) || string.IsNullOrEmpty(fullName))
            {
                ErrorMessage = "Student number and full name are required.";
                StudentId = studentId;
                StudentNumber = studentNumber;
                FullName = fullName;
                Email = email ?? "";
                YearLevel = yearLevel;
                Status = status ?? "Active";
                return Page();
            }

            if (string.IsNullOrWhiteSpace(Course))
            {
                ErrorMessage = "Please select a valid course.";
                StudentId = studentId;
                StudentNumber = studentNumber;
                FullName = fullName;
                Email = email ?? "";
                YearLevel = yearLevel;
                Status = status ?? "Active";
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "UPDATE students SET student_number = @snum, full_name = @name, email = @email, course = @course, year_level = @year, status = @status WHERE student_id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@snum", studentNumber);
                    cmd.Parameters.AddWithValue("@name", fullName);
                    cmd.Parameters.AddWithValue("@email", email ?? "");
                    cmd.Parameters.AddWithValue("@course", Course);
                    cmd.Parameters.AddWithValue("@year", yearLevel);
                    cmd.Parameters.AddWithValue("@status", status ?? "Active");
                    cmd.Parameters.AddWithValue("@id", studentId);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Student updated successfully.";
            return RedirectToPage("/Students");
        }

        private bool IsAdmin()
        {
            return (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
        }
    }
}
