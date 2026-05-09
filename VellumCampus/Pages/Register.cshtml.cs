using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VellumCampus.Infrastructure;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
{
    public class RegisterModel : PageModel
    {
        private readonly IConfiguration _config;
        public RegisterModel(IConfiguration config) { _config = config; }

        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";
        public bool IsAdmin { get; set; }
        public bool ShowStudentSuccessPopup { get; set; }
        public IReadOnlyList<CourseOption> CourseOptions => CourseCatalog.Options;
        public string SelectedCourse { get; set; } = "";

        public void OnGet()
        {
            IsAdmin = (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
        }

        public IActionResult OnPost(string fullname, string email, string password, string role, string? course)
        {
            IsAdmin = (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
            SelectedCourse = CourseCatalog.Normalize(course) ?? "";

            if (string.IsNullOrEmpty(fullname) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                ErrorMessage = "Please fill in all required fields.";
                return Page();
            }

            var allowedRoles = IsAdmin
                ? new[] { "Student", "Faculty", "Admin" }
                : new[] { "Student" };

            if (!allowedRoles.Contains(role))
            {
                role = "Student";
            }

            if (role == "Student" && string.IsNullOrWhiteSpace(SelectedCourse))
            {
                ErrorMessage = "Please select a valid course.";
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();

                string checkSql = "SELECT COUNT(*) FROM users WHERE email = @email";
                using (MySqlCommand checkCmd = new MySqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@email", email);
                    int count = Convert.ToInt32(checkCmd.ExecuteScalar());
                    if (count > 0)
                    {
                        ErrorMessage = "This email is already registered.";
                        return Page();
                    }
                }

                string insertSql = "INSERT INTO users (full_name, email, password_hash, role) VALUES (@name, @email, @password, @role)";
                using (MySqlCommand cmd = new MySqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@name", fullname);
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@password", password);
                    cmd.Parameters.AddWithValue("@role", role);
                    cmd.ExecuteNonQuery();
                }

                if (role == "Student")
                {
                    EnsureStudentRecord(conn, fullname, email, SelectedCourse);
                }
            }

            if (IsAdmin)
            {
                SuccessMessage = "Account created successfully.";
                return Page();
            }

            SuccessMessage = "Account created successfully.";
            ShowStudentSuccessPopup = true;
            return Page();
        }

        private void EnsureStudentRecord(MySqlConnection conn, string fullName, string email, string course)
        {
            string checkSql = "SELECT student_id FROM students WHERE email = @email LIMIT 1";
            using (MySqlCommand checkCmd = new MySqlCommand(checkSql, conn))
            {
                checkCmd.Parameters.AddWithValue("@email", email);
                object? existingStudentId = checkCmd.ExecuteScalar();
                if (existingStudentId != null && existingStudentId != DBNull.Value)
                {
                    string updateSql = @"
                        UPDATE students
                        SET full_name = @name,
                            course = @course,
                            status = 'Active'
                        WHERE student_id = @studentId";
                    using MySqlCommand updateCmd = new(updateSql, conn);
                    updateCmd.Parameters.AddWithValue("@name", fullName);
                    updateCmd.Parameters.AddWithValue("@course", course);
                    updateCmd.Parameters.AddWithValue("@studentId", Convert.ToInt32(existingStudentId));
                    updateCmd.ExecuteNonQuery();
                    return;
                }
            }

            string studentNumber = GenerateStudentNumber(conn);
            string insertSql = @"
                INSERT INTO students (student_number, full_name, email, course, year_level, status)
                VALUES (@studentNumber, @fullName, @email, @course, 1, 'Active')";
            using MySqlCommand insertCmd = new(insertSql, conn);
            insertCmd.Parameters.AddWithValue("@studentNumber", studentNumber);
            insertCmd.Parameters.AddWithValue("@fullName", fullName);
            insertCmd.Parameters.AddWithValue("@email", email);
            insertCmd.Parameters.AddWithValue("@course", course);
            insertCmd.ExecuteNonQuery();
        }

        private string GenerateStudentNumber(MySqlConnection conn)
        {
            string prefix = DateTime.Today.Year.ToString();
            string sql = @"
                SELECT student_number
                FROM students
                WHERE student_number LIKE @prefix
                ORDER BY student_number DESC
                LIMIT 1";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@prefix", prefix + "-%");
            object? result = cmd.ExecuteScalar();

            int nextSequence = 1;
            if (result != null && result != DBNull.Value)
            {
                string studentNumber = result.ToString() ?? "";
                string[] parts = studentNumber.Split('-', 2);
                if (parts.Length == 2 && int.TryParse(parts[1], out int currentSequence))
                {
                    nextSequence = currentSequence + 1;
                }
            }

            return $"{prefix}-{nextSequence:0000}";
        }
    }
}
