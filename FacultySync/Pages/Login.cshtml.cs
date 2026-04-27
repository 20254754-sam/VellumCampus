using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace FacultySync.Pages
{
    public class LoginModel : PageModel
    {
        private readonly IConfiguration _config;

        public LoginModel(IConfiguration config)
        {
            _config = config;
        }

        public string ErrorMessage { get; set; } = "";

        public IActionResult OnGet()
        {
            // If already logged in, go to Dashboard
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Dashboard");
            }
            return Page();
        }

        public IActionResult OnPost(string email, string password)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                ErrorMessage = "Please enter your email and password.";
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = "SELECT user_id, full_name, role FROM users WHERE email = @email AND password_hash = @password";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@email", email);
                    cmd.Parameters.AddWithValue("@password", password);

                    using (
                        var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            HttpContext.Session.SetString("UserId", reader.GetInt32(0).ToString());
                            HttpContext.Session.SetString("UserName", reader.GetString(1));
                            HttpContext.Session.SetString("UserEmail", email);
                            HttpContext.Session.SetString("UserRole", reader.GetString(2));
                            return RedirectToPage("/Dashboard");
                        }
                        else
                        {
                            ErrorMessage = "Incorrect email or password. Please try again.";
                            return Page();
                        }
                    }
                }
            }
        }
    }
}
