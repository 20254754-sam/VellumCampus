namespace VellumCampus.Models
{
    public class StudentNotification
    {
        public int NotificationId { get; set; }
        public int StudentId { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        public string Type { get; set; } = "";
        public bool IsRead { get; set; }
        public string RelatedUrl { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
