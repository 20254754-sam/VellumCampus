namespace VellumCampus.Models
{
    public class TaskSubmission
    {
        public int SubmissionId { get; set; }
        public int TaskId { get; set; }
        public int StudentId { get; set; }
        public string StudentNumber { get; set; } = "";
        public string StudentName { get; set; } = "";
        public string ResponseText { get; set; } = "";
        public string FilePath { get; set; } = "";
        public DateTime SubmittedAt { get; set; }
        public string SubmissionStatus { get; set; } = "";
        public string OriginalFileName { get; set; } = "";
        public List<TaskSubmissionAttachment> Attachments { get; set; } = new();
        public bool HasFile => Attachments.Count > 0 || !string.IsNullOrWhiteSpace(FilePath);
    }
}
