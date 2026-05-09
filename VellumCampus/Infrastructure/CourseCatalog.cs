namespace VellumCampus.Infrastructure
{
    public sealed record CourseOption(string Code, string Name)
    {
        public string Label => $"{Code} ({Name})";
    }

    public static class CourseCatalog
    {
        private static readonly CourseOption[] CourseList =
        {
            new("BSIT", "Information Technology"),
            new("BSCS", "Computer Science"),
            new("BSCpE", "Computer Engineering"),
            new("BSN", "Nursing"),
            new("BSMLS", "Medical Laboratory Science / MedTech"),
            new("BSPT", "Physical Therapy"),
            new("BS Psych", "Psychology"),
            new("BSA", "Accountancy"),
            new("BSMA", "Management Accounting"),
            new("BSBA", "Business Administration"),
            new("BSHM", "Hospitality Management"),
            new("BSTM", "Tourism Management"),
            new("BS Crim", "Criminology"),
            new("BSFS", "Forensic Science"),
            new("BS Arch", "Architecture"),
            new("BSCE", "Civil Engineering"),
            new("BSECE", "Electronics Engineering"),
            new("BSESE", "Environmental and Sanitary Engineering"),
            new("BSEd", "Secondary Education"),
            new("BEEd", "Elementary Education"),
            new("BPEd", "Physical Education"),
            new("BCAEd", "Culture and Arts Education"),
            new("BSESS", "Exercise and Sports Sciences")
        };

        public static IReadOnlyList<CourseOption> Options => CourseList;

        public static string DefaultCode => CourseList[0].Code;

        public static string? Normalize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            string trimmed = value.Trim();
            CourseOption? match = CourseList.FirstOrDefault(course =>
                string.Equals(course.Code, trimmed, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(course.Label, trimmed, StringComparison.OrdinalIgnoreCase));

            return match?.Code;
        }
    }
}
