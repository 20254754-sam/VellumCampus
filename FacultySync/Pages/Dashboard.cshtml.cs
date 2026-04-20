using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;
using FacultySync.Models;

namespace FacultySync.Pages
{
    public class DashboardModel : PageModel
    {
        private readonly IConfiguration _config;
        public DashboardModel(IConfiguration config) { _config = config; }

        public string UserName { get; set; } = "";
        public int TotalStudents { get; set; }
        public int TotalSubjects { get; set; }
        public int TodayAttendance { get; set; }
        public int LowGradeCount { get; set; }
        public List<Student> RecentStudents { get; set; } = new List<Student>();

        public IActionResult OnGet()
        {
            // Check login
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserName = HttpContext.Session.GetString("UserName") ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                // Count total students
                string countStudents = "SELECT COUNT(*) FROM students WHERE status = 'Active'";
                using (MySqlCommand cmd = new MySqlCommand(countStudents, conn))
                {
                    TotalStudents = Convert.ToInt32(cmd.ExecuteScalar());
                }

                // Count total subjects
                string countSubjects = "SELECT COUNT(*) FROM subjects";
                using (MySqlCommand cmd = new MySqlCommand(countSubjects, conn))
                {
                    TotalSubjects = Convert.ToInt32(cmd.ExecuteScalar());
                }

                // Count today's present attendance
                string countAttendance = "SELECT COUNT(*) FROM attendance WHERE attendance_date = CURDATE() AND status = 'Present'";
                using (MySqlCommand cmd = new MySqlCommand(countAttendance, conn))
                {
                    TodayAttendance = Convert.ToInt32(cmd.ExecuteScalar());
                }

                // Count students with low final grades (below 75)
                string countLow = "SELECT COUNT(DISTINCT student_id) FROM grades WHERE final_grade < 75 AND final_grade > 0";
                using (MySqlCommand cmd = new MySqlCommand(countLow, conn))
                {
                    LowGradeCount = Convert.ToInt32(cmd.ExecuteScalar());
                }

                // Get 5 recent students
                string recentSql = "SELECT student_id, student_number, full_name, course, year_level, section, status FROM students ORDER BY student_id DESC LIMIT 5";
                using (MySqlCommand cmd = new MySqlCommand(recentSql, conn))
                {
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            RecentStudents.Add(new Student
                            {
                                StudentId = reader.GetInt32(0),
                                StudentNumber = reader.GetString(1),
                                FullName = reader.GetString(2),
                                Course = reader.GetString(3),
                                YearLevel = reader.GetInt32(4),
                                Section = reader.GetString(5),
                                Status = reader.GetString(6)
                            });
                        }
                    }
                }
            }

            return Page();
        }
    }
}
