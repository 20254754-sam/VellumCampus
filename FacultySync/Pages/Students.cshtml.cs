using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class StudentsModel : PageModel
    {
        private readonly IConfiguration _config;
        public StudentsModel(IConfiguration config) { _config = config; }

        public List<Student> StudentList { get; set; } = new List<Student>();
        public string SuccessMessage { get; set; } = "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "SELECT student_id, student_number, full_name, email, course, year_level, section, status FROM students ORDER BY full_name";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            StudentList.Add(new Student
                            {
                                StudentId = reader.GetInt32(0),
                                StudentNumber = reader.GetString(1),
                                FullName = reader.GetString(2),
                                Email = reader.IsDBNull(3) ? "" : reader.GetString(3),
                                Course = reader.IsDBNull(4) ? "" : reader.GetString(4),
                                YearLevel = reader.IsDBNull(5) ? 1 : reader.GetInt32(5),
                                Section = reader.IsDBNull(6) ? "" : reader.GetString(6),
                                Status = reader.IsDBNull(7) ? "Active" : reader.GetString(7)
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
            {
                return RedirectToPage("/Login");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "DELETE FROM students WHERE student_id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Student deleted successfully.";
            return RedirectToPage("/Students");
        }
    }
}
