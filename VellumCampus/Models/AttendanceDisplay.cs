namespace VellumCampus.Models
{
    public class AttendanceDisplay
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string StudentName { get; set; } = "";
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string Status { get; set; } = "";
        public DateTime Date { get; set; }
    }
}
