namespace VellumCampus.Models
{
    public class TaskSubmissionAttachment
    {
        public int AttachmentId { get; set; }
        public int SubmissionId { get; set; }
        public string FilePath { get; set; } = "";
        public string OriginalFileName { get; set; } = "";
        public string ContentType { get; set; } = "";

        public bool IsImage =>
            ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            || HasImageExtension(OriginalFileName);

        public string FileExtension
        {
            get
            {
                string extension = Path.GetExtension(OriginalFileName ?? "").TrimStart('.');
                return string.IsNullOrWhiteSpace(extension) ? "FILE" : extension.ToUpperInvariant();
            }
        }

        private static bool HasImageExtension(string fileName)
        {
            string extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
            return extension is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".svg";
        }
    }
}
