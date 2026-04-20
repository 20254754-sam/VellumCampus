using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Http;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class AttendancePageModel : PageModel
    {
        private readonly IConfiguration _config;

        public AttendancePageModel(IConfiguration config)
        {
            _config = config;
        }

        public List<AttendanceDisplay> AttendanceList { get; set; } = new List<AttendanceDisplay>();
        public string SuccessMessage { get; set; } = "";

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            LoadAttendance();
            return Page();
        }

        public IActionResult OnPostSaveAttendance(string studentName, string status)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = "INSERT INTO attendance (student_name, status, date) VALUES (@name, @status, @date)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@name", studentName ?? "");
                    cmd.Parameters.AddWithValue("@status", status ?? "Present");
                    cmd.Parameters.AddWithValue("@date", DateTime.Now);
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Saved";
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = "DELETE FROM attendance WHERE id = @id";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
            }

            return RedirectToPage();
        }

        private void LoadAttendance()
        {
            AttendanceList.Clear();

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string sql = "SELECT id, student_name, status, date FROM attendance ORDER BY date DESC";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            AttendanceList.Add(new AttendanceDisplay
                            {
                                Id = reader.GetInt32(0),
                                StudentName = reader.GetString(1),
                                Status = reader.GetString(2),
                                Date = reader.GetDateTime(3)
                            });
                        }
                    }
                }
            }
        }
    }
}