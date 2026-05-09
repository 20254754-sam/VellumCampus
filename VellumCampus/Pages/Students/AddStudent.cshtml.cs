using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VellumCampus.Infrastructure;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages.Students
{
    public class AddStudentModel : PageModel
    {
        private readonly IConfiguration _config;
        public AddStudentModel(IConfiguration config) { _config = config; }

        public string ErrorMessage { get; set; } = "";
        public IReadOnlyList<CourseOption> CourseOptions => CourseCatalog.Options;
        public string SelectedCourse { get; set; } = "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");
            if (!IsAdmin())
                return RedirectToPage("/Dashboard");
            return Page();
        }

        public IActionResult OnPost(string studentNumber, string fullName, string email,
                                    string course, int yearLevel, string status)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            SelectedCourse = CourseCatalog.Normalize(course) ?? "";

            if (string.IsNullOrEmpty(studentNumber) || string.IsNullOrEmpty(fullName))
            {
                ErrorMessage = "Student number and full name are required.";
                return Page();
            }

            if (string.IsNullOrWhiteSpace(SelectedCourse))
            {
                ErrorMessage = "Please select a valid course.";
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string checkSql = "SELECT COUNT(*) FROM students WHERE student_number = @snum";
                using (MySqlCommand checkCmd = new MySqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@snum", studentNumber);
                    int count = Convert.ToInt32(checkCmd.ExecuteScalar());
                    if (count > 0)
                    {
                        ErrorMessage = "This student number is already registered.";
                        return Page();
                    }
                }

                string sql = "INSERT INTO students (student_number, full_name, email, course, year_level, status) VALUES (@snum, @name, @email, @course, @year, @status)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@snum", studentNumber);
                    cmd.Parameters.AddWithValue("@name", fullName);
                    cmd.Parameters.AddWithValue("@email", email ?? "");
                    cmd.Parameters.AddWithValue("@course", SelectedCourse);
                    cmd.Parameters.AddWithValue("@year", yearLevel);
                    cmd.Parameters.AddWithValue("@status", status ?? "Active");
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Student added successfully.";
            return RedirectToPage("/Students");
        }

        private bool IsAdmin()
        {
            return (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
        }
    }
}
