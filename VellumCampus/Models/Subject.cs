namespace VellumCampus.Models
{
    public class Subject
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string Section { get; set; } = "";
        public int FacultyId { get; set; }
        public string FacultyName { get; set; } = "";
    }
}
