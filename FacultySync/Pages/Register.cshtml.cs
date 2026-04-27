using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace FacultySync.Pages
{
    public class RegisterModel : PageModel
    {
        private readonly IConfiguration _config;
        public RegisterModel(IConfiguration config) { _config = config; }

        public string ErrorMessage { get; set; } = "";
        public string SuccessMessage { get; set; } = "";
        public bool IsAdmin { get; set; }

        public void OnGet()
        {
            IsAdmin = (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";
        }

        public IActionResult OnPost(string fullname, string email, string password, string role)
        {
            IsAdmin = (HttpContext.Session.GetString("UserRole") ?? "") == "Admin";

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
            }

            if (IsAdmin)
            {
                SuccessMessage = "Account created successfully.";
                return Page();
            }

            return RedirectToPage("/Login");
        }
    }
}
