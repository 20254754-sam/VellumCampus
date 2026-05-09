using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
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
            email = (email ?? "").Trim();
            password = password ?? "";

            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            {
                ErrorMessage = "Please enter your email and password.";
                return Page();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            try
            {
                using (MySqlConnection conn = new MySqlConnection(connString))
                {
                    conn.Open();
                    string sql = "SELECT user_id, full_name, role FROM users WHERE email = @email AND password_hash = @password";
                    using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@email", email);
                        cmd.Parameters.AddWithValue("@password", password);

                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                HttpContext.Session.SetString("UserId", reader.GetInt32(0).ToString());
                                HttpContext.Session.SetString("UserName", reader.GetString(1));
                                HttpContext.Session.SetString("UserEmail", email);
                                HttpContext.Session.SetString("UserRole", reader.GetString(2));
                                return RedirectToPage("/Dashboard");
                            }

                            ErrorMessage = "Incorrect email or password. Please try again.";
                            return Page();
                        }
                    }
                }
            }
            catch (MySqlException)
            {
                ErrorMessage = "Login could not reach the database right now. Please check the database connection and try again.";
                return Page();
            }
            catch (Exception)
            {
                ErrorMessage = "The account was found, but the workspace could not be loaded after sign-in. Please try again.";
                return Page();
            }
        }
    }
}
