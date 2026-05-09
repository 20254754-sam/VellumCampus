using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages.Grades
{
    public class EditGradeModel : PageModel
    {
        private readonly IConfiguration _config;
        public EditGradeModel(IConfiguration config) { _config = config; }

        public int GradeId { get; set; }
        public string StudentName { get; set; } = "";
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public decimal Prelim { get; set; }
        public decimal Midterm { get; set; }
        public decimal Finals { get; set; }
        public decimal FinalGrade { get; set; }
        public string ErrorMessage { get; set; } = "";
        public string UserRole { get; set; } = "";
        public string ReturnPageName { get; set; } = "";
        public int ReturnSubjectId { get; set; }
        public string ReturnSection { get; set; } = "";

        public IActionResult OnGet(int id, string? returnPage, int? subjectId, string? section)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            ReturnPageName = NormalizeReturnPage(returnPage);
            ReturnSubjectId = subjectId ?? 0;
            ReturnSection = section ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = @"
                    SELECT g.grade_id, s.full_name, sub.subject_code, sub.subject_name,
                           g.prelim, g.midterm, g.finals, g.final_grade
                    FROM grades g
                    JOIN students s ON g.student_id = s.student_id
                    JOIN subjects sub ON g.subject_id = sub.subject_id
                    WHERE g.grade_id = @id
                      AND (@isAdmin = 1 OR sub.faculty_id = @facultyId)";

                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                    cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            GradeId = reader.GetInt32(0);
                            StudentName = reader.GetString(1);
                            SubjectCode = reader.GetString(2);
                            SubjectName = reader.GetString(3);
                            Prelim = reader.IsDBNull(4) ? 0 : reader.GetDecimal(4);
                            Midterm = reader.IsDBNull(5) ? 0 : reader.GetDecimal(5);
                            Finals = reader.IsDBNull(6) ? 0 : reader.GetDecimal(6);
                            FinalGrade = reader.IsDBNull(7) ? 0 : reader.GetDecimal(7);
                        }
                        else
                        {
                            return RedirectToPage("/Grades");
                        }
                    }
                }
            }
            return Page();
        }

        public IActionResult OnPost(int gradeId, decimal prelim, decimal midterm, decimal finals, decimal finalGrade, string? returnPage, int? returnSubjectId, string? returnSection)
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
                return RedirectToPage("/Login");

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            if (!CanManageGrades())
                return RedirectToPage("/Dashboard");

            ReturnPageName = NormalizeReturnPage(returnPage);
            ReturnSubjectId = returnSubjectId ?? 0;
            ReturnSection = returnSection ?? "";

            string remarks = finalGrade >= 75 ? "Passed" : "Failed";
            string connString = _config.GetConnectionString("DefaultConnection")!;

            using (MySqlConnection conn = new MySqlConnection(connString))
            {
                conn.Open();
                string sql = @"
                    UPDATE grades g
                    JOIN subjects sub ON g.subject_id = sub.subject_id
                    SET g.prelim = @prelim, g.midterm = @midterm, g.finals = @finals, g.final_grade = @final, g.remarks = @remarks
                    WHERE g.grade_id = @id
                      AND (@isAdmin = 1 OR sub.faculty_id = @facultyId)";
                using (MySqlCommand cmd = new MySqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@prelim", prelim);
                    cmd.Parameters.AddWithValue("@midterm", midterm);
                    cmd.Parameters.AddWithValue("@finals", finals);
                    cmd.Parameters.AddWithValue("@final", finalGrade);
                    cmd.Parameters.AddWithValue("@remarks", remarks);
                    cmd.Parameters.AddWithValue("@id", gradeId);
                    cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
                    cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
                    cmd.ExecuteNonQuery();
                }
            }

            TempData["SuccessMessage"] = "Grade updated successfully.";
            if (ReturnPageName == "Reports")
            {
                return RedirectToPage("/Reports", new { subjectId = ReturnSubjectId, section = ReturnSection });
            }

            return RedirectToPage("/Grades", new { subjectId = ReturnSubjectId, section = ReturnSection });
        }

        private static string NormalizeReturnPage(string? returnPage)
        {
            return string.Equals(returnPage, "Reports", StringComparison.OrdinalIgnoreCase)
                ? "Reports"
                : "Grades";
        }

        private bool CanManageGrades()
        {
            return UserRole == "Admin" || UserRole == "Faculty";
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }
    }
}
