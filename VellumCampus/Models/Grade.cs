namespace VellumCampus.Models
{
    public class Grade
    {
        public int GradeId { get; set; }
        public int StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string StudentNumber { get; set; } = "";
        public int SubjectId { get; set; }
        public string SubjectName { get; set; } = "";
        public string SubjectCode { get; set; } = "";
        public decimal Prelim { get; set; }
        public decimal Midterm { get; set; }
        public decimal Finals { get; set; }
        public decimal FinalGrade { get; set; }
        public string Remarks { get; set; } = "";
    }
}
