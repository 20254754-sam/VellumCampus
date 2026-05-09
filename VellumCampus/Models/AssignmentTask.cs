namespace VellumCampus.Models
{
    public class AssignmentTask
    {
        public int TaskId { get; set; }
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string TargetSection { get; set; } = "";
        public string Title { get; set; } = "";
        public string Instructions { get; set; } = "";
        public DateTime DueAt { get; set; }
        public bool RequiresFile { get; set; }
        public int CreatedByUserId { get; set; }
        public string CreatedByName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public string Section { get; set; } = "";
        public int SubmissionCount { get; set; }
        public int EnrolledStudentCount { get; set; }
        public bool HasSubmission { get; set; }
        public bool IsLate { get; set; }
        public bool IsDueSoon { get; set; }
    }
}
