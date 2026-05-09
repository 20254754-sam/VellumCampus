namespace VellumCampus.Models
{
    public class Student
    {
        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string Course { get; set; } = "";
        public int YearLevel { get; set; }
        public string Section { get; set; } = "";
        public string Status { get; set; } = "Active";
    }
}
