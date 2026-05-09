using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace VellumCampus.Pages
{
    public class IndexModel : PageModel
    {
        public IActionResult OnGet()
        {
            // If the user is already logged in, go to Dashboard
            if (!string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Dashboard");
            }

            // Otherwise go to Login
            return RedirectToPage("/Login");
        }
    }
}
