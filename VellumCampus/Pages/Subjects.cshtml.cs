using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using VellumCampus.Models;

namespace VellumCampus.Pages
{
    public class SubjectsModel : PageModel
    {
        private readonly IConfiguration _config;
        public SubjectsModel(IConfiguration config) { _config = config; }

        public List<Subject> SubjectList { get; set; } = new List<Subject>();
        public Dictionary<int, string> FacultyOptions { get; set; } = new Dictionary<int, string>();
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            LoadData();
            return Page();
        }

        public IActionResult OnPostAdd(string subjectCode, string subjectName, int facultyId)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            if (string.IsNullOrEmpty(subjectCode) || string.IsNullOrEmpty(subjectName))
            {
                ErrorMessage = "Subject code and name are required.";
                LoadData();
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "INSERT INTO subjects (subject_code, subject_name, faculty_id) VALUES (@code, @name, @faculty)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@code", subjectCode);
                    cmd.Parameters.AddWithValue("@name", subjectName);
                    cmd.Parameters.AddWithValue("@faculty", facultyId == 0 ? (object)DBNull.Value : facultyId);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Subject added successfully.";
            return RedirectToPage("/Subjects");
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            if (!IsAdmin())
                return RedirectToPage("/Dashboard");

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "DELETE FROM subjects WHERE subject_id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Subject deleted.";
            return RedirectToPage("/Subjects");
        }

        private void LoadData()
        {
            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = @"
                    SELECT s.subject_id, s.subject_code, s.subject_name,
                           COALESCE(u.full_name, '') as faculty_name
                    FROM subjects s
                    LEFT JOIN users u ON s.faculty_id = u.user_id
                    ORDER BY s.subject_code";

                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        SubjectList.Add(new Subject
                        {
                            SubjectId = reader.GetInt32(0),
                            SubjectCode = reader.GetString(1),
                            SubjectName = reader.GetString(2),
                            FacultyName = reader.GetString(3)
                        });
                    }
                }

                string facultySql = "SELECT user_id, full_name FROM users WHERE role = 'Faculty' ORDER BY full_name";
                using (MySqlCommand cmd = new MySqlCommand(facultySql, conn))
                using (var reader = cmd.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        FacultyOptions.Add(reader.GetInt32(0), reader.GetString(1));
                    }
                }
            }
        }

        private bool IsAdmin()
        {
            return (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
        }
    }
}
