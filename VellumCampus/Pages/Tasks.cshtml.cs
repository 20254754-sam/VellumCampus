using VellumCampus.Infrastructure;
using VellumCampus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySql.Data.MySqlClient;

namespace VellumCampus.Pages
{
    public class StudentTaskItem
    {
        public AssignmentTask Task { get; set; } = new();
        public TaskSubmission? Submission { get; set; }
    }

    public class StudentTaskSubjectItem
    {
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string Section { get; set; } = "";
        public int TaskCount { get; set; }
    }

    public class FacultyTaskReviewItem
    {
        public AssignmentTask Task { get; set; } = new();
        public List<TaskSubmission> Submissions { get; set; } = new();
    }

    public class FacultyClassAnnouncementItem
    {
        public int AnnouncementId { get; set; }
        public int SubjectId { get; set; }
        public string SubjectCode { get; set; } = "";
        public string SubjectName { get; set; } = "";
        public string TargetSection { get; set; } = "";
        public string Title { get; set; } = "";
        public string Body { get; set; } = "";
        public string AuthorName { get; set; } = "";
        public DateTime CreatedAt { get; set; }
        public List<TaskSubmissionAttachment> Attachments { get; set; } = new();
    }

    public class TasksModel : PageModel
    {
        private readonly IConfiguration _config;
        private readonly IWebHostEnvironment _environment;

        public TasksModel(IConfiguration config, IWebHostEnvironment environment)
        {
            _config = config;
            _environment = environment;
        }

        public string UserRole { get; set; } = "";
        public string SuccessMessage { get; set; } = "";
        public string ErrorMessage { get; set; } = "";
        public bool HasLinkedStudentRecord { get; set; }
        public int LinkedStudentId { get; set; }
        public Dictionary<int, string> SubjectOptions { get; set; } = new();
        public Dictionary<string, string> SubjectSectionOptions { get; set; } = new();
        public Dictionary<int, List<string>> SubjectSections { get; set; } = new();
        public List<StudentTaskItem> StudentTasks { get; set; } = new();
        public List<StudentTaskSubjectItem> StudentSubjects { get; set; } = new();
        public List<FacultyTaskReviewItem> FacultyTaskReviews { get; set; } = new();
        public List<FacultyClassAnnouncementItem> FacultyClassAnnouncements { get; set; } = new();
        public int PendingTaskCount { get; set; }
        public int DueTodayCount { get; set; }
        public int DueThisWeekCount { get; set; }
        public int DueNextWeekCount { get; set; }
        public int DueLaterCount { get; set; }
        public int NoDueDateCount { get; set; }
        public int MissingTaskCount { get; set; }
        public int DoneTaskCount { get; set; }

        public IActionResult OnGet()
        {
            if (string.IsNullOrEmpty(HttpContext.Session.GetString("UserName")))
            {
                return RedirectToPage("/Login");
            }

            UserRole = HttpContext.Session.GetString("UserRole") ?? "";
            SuccessMessage = TempData["SuccessMessage"]?.ToString() ?? "";
            ErrorMessage = TempData["ErrorMessage"]?.ToString() ?? "";

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            if (UserRole == "Student")
            {
                LoadStudentTasks(conn);
            }
            else if (UserRole == "Faculty" || UserRole == "Admin")
            {
                LoadFacultySubjects(conn);
                LoadFacultyTaskReviews(conn);
                LoadFacultyClassAnnouncements(conn);
            }
            else
            {
                return RedirectToPage("/Dashboard");
            }

            return Page();
        }

        public IActionResult OnPostCreateTask(int subjectId, string? targetSection, string title, string instructions, DateTime dueAt, bool requiresFile)
        {
            if (!CanManageTasks())
            {
                return RedirectToPage("/Dashboard");
            }

            title = (title ?? "").Trim();
            instructions = (instructions ?? "").Trim();
            targetSection = (targetSection ?? "").Trim();
            if (subjectId <= 0 || string.IsNullOrWhiteSpace(targetSection) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(instructions) || dueAt == default)
            {
                TempData["ErrorMessage"] = "Complete the subject, section, title, instructions, and due date.";
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            if (!CanAccessSubject(conn, subjectId))
            {
                TempData["ErrorMessage"] = "You can only create tasks for subjects in your workspace.";
                return RedirectToPage();
            }

            string insertSql = @"
                INSERT INTO assignment_tasks (subject_id, target_section, title, instructions, due_at, requires_file, created_by_user_id, created_at)
                VALUES (@subjectId, @targetSection, @title, @instructions, @dueAt, @requiresFile, @createdByUserId, NOW())";
            using MySqlCommand cmd = new(insertSql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@targetSection", targetSection);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@instructions", instructions);
            cmd.Parameters.AddWithValue("@dueAt", dueAt);
            cmd.Parameters.AddWithValue("@requiresFile", requiresFile ? 1 : 0);
            cmd.Parameters.AddWithValue("@createdByUserId", GetCurrentUserId());
            cmd.ExecuteNonQuery();

            string subjectName = GetSubjectLabel(conn, subjectId, targetSection);
            AcademicFeatureSupport.NotifyStudentsInSubject(
                conn,
                subjectId,
                targetSection,
                "New task available",
                $"A new task was posted in {subjectName}: {title}",
                "Task",
                "/Tasks");

            TempData["SuccessMessage"] = "Task created and students were notified.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostPublishClassAnnouncementAsync(int subjectId, string? targetSection, string title, string body, List<IFormFile>? announcementFiles)
        {
            if (!CanManageTasks())
            {
                return RedirectToPage("/Dashboard");
            }

            title = (title ?? "").Trim();
            body = (body ?? "").Trim();
            targetSection = (targetSection ?? "").Trim();
            if (subjectId <= 0 || string.IsNullOrWhiteSpace(targetSection) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
            {
                TempData["ErrorMessage"] = "Complete the subject, section, title, and announcement message.";
                return RedirectToPage();
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            if (!CanAccessSubject(conn, subjectId))
            {
                TempData["ErrorMessage"] = "You can only post announcements for subjects in your workspace.";
                return RedirectToPage();
            }

            int authorId = GetCurrentUserId();
            string authorName = HttpContext.Session.GetString("UserName") ?? "";
            string authorRole = HttpContext.Session.GetString("UserRole") ?? "";

            string sql = @"
                INSERT INTO announcements (
                    title, body, type_label, status, author_user_id, author_name, author_role, subject_id, target_section, published_at
                )
                VALUES (
                    @title, @body, @typeLabel, 'Published', @authorUserId, @authorName, @authorRole, @subjectId, @targetSection, NOW()
                )";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@body", body);
            cmd.Parameters.AddWithValue("@typeLabel", "Class Announcement");
            cmd.Parameters.AddWithValue("@authorUserId", authorId);
            cmd.Parameters.AddWithValue("@authorName", authorName);
            cmd.Parameters.AddWithValue("@authorRole", authorRole);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@targetSection", targetSection);
            cmd.ExecuteNonQuery();

            int announcementId = Convert.ToInt32(cmd.LastInsertedId);
            List<IFormFile> validFiles = (announcementFiles ?? new List<IFormFile>())
                .Where(file => file != null && file.Length > 0)
                .ToList();
            if (announcementId > 0 && validFiles.Count > 0)
            {
                await SaveAnnouncementFilesAsync(conn, announcementId, validFiles);
            }

            string subjectLabel = GetSubjectLabel(conn, subjectId, targetSection);
            AcademicFeatureSupport.NotifyStudentsInSubject(
                conn,
                subjectId,
                targetSection,
                title,
                $"New class announcement in {subjectLabel}: {body}",
                "Announcement",
                "/Tasks");

            TempData["SuccessMessage"] = "Class announcement posted for the selected students.";
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteTask(int taskId)
        {
            if (!CanManageTasks())
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            int subjectId = GetTaskSubjectId(conn, taskId);
            if (subjectId <= 0)
            {
                TempData["ErrorMessage"] = "That task could not be found.";
                return RedirectToPage();
            }

            if (!CanAccessSubject(conn, subjectId))
            {
                TempData["ErrorMessage"] = "You can only delete tasks from subjects in your workspace.";
                return RedirectToPage();
            }

            List<string> filesToDelete = LoadTaskFilePaths(conn, taskId);

            using MySqlCommand deleteFilesCmd = new(@"
                DELETE tsf
                FROM task_submission_files tsf
                JOIN task_submissions ts ON ts.submission_id = tsf.submission_id
                WHERE ts.task_id = @taskId", conn);
            deleteFilesCmd.Parameters.AddWithValue("@taskId", taskId);
            deleteFilesCmd.ExecuteNonQuery();

            using MySqlCommand deleteSubmissionsCmd = new("DELETE FROM task_submissions WHERE task_id = @taskId", conn);
            deleteSubmissionsCmd.Parameters.AddWithValue("@taskId", taskId);
            deleteSubmissionsCmd.ExecuteNonQuery();

            using MySqlCommand deleteTaskCmd = new("DELETE FROM assignment_tasks WHERE task_id = @taskId", conn);
            deleteTaskCmd.Parameters.AddWithValue("@taskId", taskId);
            int rows = deleteTaskCmd.ExecuteNonQuery();

            DeleteStoredFiles(filesToDelete);

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? "Task deleted."
                : "That task could not be deleted.";
            return RedirectToPage();
        }

        public IActionResult OnPostDeleteClassAnnouncement(int announcementId)
        {
            if (!CanManageTasks())
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            int subjectId = GetClassAnnouncementSubjectId(conn, announcementId);
            if (subjectId <= 0)
            {
                TempData["ErrorMessage"] = "That class announcement could not be found.";
                return RedirectToPage();
            }

            if (!CanAccessSubject(conn, subjectId))
            {
                TempData["ErrorMessage"] = "You can only delete announcements from subjects in your workspace.";
                return RedirectToPage();
            }

            List<string> filesToDelete = LoadAnnouncementFilePaths(conn, announcementId);

            using MySqlCommand deleteFilesCmd = new("DELETE FROM announcement_files WHERE announcement_id = @announcementId", conn);
            deleteFilesCmd.Parameters.AddWithValue("@announcementId", announcementId);
            deleteFilesCmd.ExecuteNonQuery();

            using MySqlCommand deleteAnnouncementCmd = new(@"
                DELETE FROM announcements
                WHERE announcement_id = @announcementId
                  AND type_label = 'Class Announcement'", conn);
            deleteAnnouncementCmd.Parameters.AddWithValue("@announcementId", announcementId);
            int rows = deleteAnnouncementCmd.ExecuteNonQuery();

            DeleteStoredFiles(filesToDelete);

            TempData[rows > 0 ? "SuccessMessage" : "ErrorMessage"] = rows > 0
                ? "Class announcement deleted."
                : "That class announcement could not be deleted.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSubmitTaskAsync(int taskId, string? responseText, List<IFormFile>? uploadFiles)
        {
            if ((HttpContext.Session.GetString("UserRole") ?? "") != "Student")
            {
                return RedirectToPage("/Dashboard");
            }

            string connString = _config.GetConnectionString("DefaultConnection")!;
            using MySqlConnection conn = new(connString);
            conn.Open();
            EnsureSupportingTables(conn);

            int studentId = ResolveLinkedStudentId(conn);
            if (studentId <= 0)
            {
                TempData["ErrorMessage"] = "This account is not linked to a student record yet.";
                return RedirectToPage();
            }

            TaskContext? taskContext = LoadTaskContextForStudent(conn, taskId, studentId);
            if (taskContext == null)
            {
                TempData["ErrorMessage"] = "That task is not available for this account.";
                return RedirectToPage();
            }

            string trimmedResponse = (responseText ?? "").Trim();
            List<IFormFile> validFiles = (uploadFiles ?? new List<IFormFile>())
                .Where(file => file != null && file.Length > 0)
                .ToList();
            bool hasExistingFiles = ExistingSubmissionHasFile(conn, taskId, studentId);

            if (string.IsNullOrWhiteSpace(trimmedResponse) && validFiles.Count == 0 && !hasExistingFiles)
            {
                TempData["ErrorMessage"] = "Add a response or upload at least one file before submitting.";
                return RedirectToPage();
            }

            if (taskContext.RequiresFile && validFiles.Count == 0 && !hasExistingFiles)
            {
                TempData["ErrorMessage"] = "This task requires at least one file attachment.";
                return RedirectToPage();
            }

            string storedFilePath = LoadExistingFilePath(conn, taskId, studentId);
            string originalFileName = LoadExistingOriginalFileName(conn, taskId, studentId);

            DateTime submittedAt = DateTime.Now;
            bool onTime = submittedAt <= taskContext.DueAt;
            string submissionStatus = onTime ? "On Time" : "Late";

            string upsertSql = @"
                INSERT INTO task_submissions (
                    task_id, student_id, response_text, file_path, original_file_name, submitted_at, submission_status
                )
                VALUES (@taskId, @studentId, @responseText, @filePath, @originalFileName, @submittedAt, @submissionStatus)
                ON DUPLICATE KEY UPDATE
                    response_text = VALUES(response_text),
                    file_path = VALUES(file_path),
                    original_file_name = VALUES(original_file_name),
                    submitted_at = VALUES(submitted_at),
                    submission_status = VALUES(submission_status)";
            using MySqlCommand cmd = new(upsertSql, conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            cmd.Parameters.AddWithValue("@responseText", trimmedResponse);
            cmd.Parameters.AddWithValue("@filePath", string.IsNullOrWhiteSpace(storedFilePath) ? DBNull.Value : storedFilePath);
            cmd.Parameters.AddWithValue("@originalFileName", string.IsNullOrWhiteSpace(originalFileName) ? DBNull.Value : originalFileName);
            cmd.Parameters.AddWithValue("@submittedAt", submittedAt);
            cmd.Parameters.AddWithValue("@submissionStatus", submissionStatus);
            cmd.ExecuteNonQuery();

            int submissionId = ResolveSubmissionId(conn, taskId, studentId);
            if (submissionId > 0 && validFiles.Count > 0)
            {
                List<TaskSubmissionAttachment> savedFiles = await SaveSubmissionFilesAsync(conn, taskId, studentId, submissionId, validFiles);
                TaskSubmissionAttachment firstAttachment = savedFiles[0];
                SyncLegacySubmissionFileColumns(conn, submissionId, firstAttachment.FilePath, firstAttachment.OriginalFileName);
            }
            else if (submissionId > 0)
            {
                SyncLegacyColumnsFromExistingAttachments(conn, submissionId);
            }

            if (onTime)
            {
                AcademicFeatureSupport.UpsertAttendanceFromOnTimeSubmission(conn, studentId, taskContext.SubjectId, submittedAt.Date);
            }
            else
            {
                AcademicFeatureSupport.CreateNotification(
                    conn,
                    studentId,
                    "Late submission recorded",
                    $"Your submission for {taskContext.Title} in {taskContext.SubjectCode} was marked late.",
                    "Late Submission",
                    "/Tasks");
            }

            TempData["SuccessMessage"] = onTime
                ? "Submission saved and attendance updated to Present for today."
                : "Submission saved and marked late.";
            return RedirectToPage();
        }

        private void LoadStudentTasks(MySqlConnection conn)
        {
            LinkedStudentId = ResolveLinkedStudentId(conn);
            HasLinkedStudentRecord = LinkedStudentId > 0;
            if (!HasLinkedStudentRecord)
            {
                return;
            }

            LoadStudentSubjects(conn);

            List<StudentTaskItem> items = new();
            string sql = @"
                SELECT t.task_id, t.subject_id, sub.subject_code, sub.subject_name, t.title, t.instructions,
                       t.target_section, t.due_at, t.requires_file, t.created_by_user_id, COALESCE(u.full_name, ''), t.created_at,
                       COALESCE(ss.section, ''),
                       ts.submission_id, ts.response_text, COALESCE(ts.file_path, ''), COALESCE(ts.original_file_name, ''),
                       ts.submitted_at, COALESCE(ts.submission_status, '')
                FROM assignment_tasks t
                JOIN subject_students ss
                    ON ss.subject_id = t.subject_id
                   AND ss.student_id = @studentId
                   AND ss.is_active = 1
                   AND (t.target_section = '' OR t.target_section = ss.section)
                JOIN subjects sub ON sub.subject_id = t.subject_id
                LEFT JOIN users u ON u.user_id = t.created_by_user_id
                LEFT JOIN task_submissions ts
                    ON ts.task_id = t.task_id
                   AND ts.student_id = @studentId
                ORDER BY t.due_at ASC, t.created_at DESC";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", LinkedStudentId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                AssignmentTask task = new()
                {
                    TaskId = reader.GetInt32(0),
                    SubjectId = reader.GetInt32(1),
                    SubjectCode = reader.GetString(2),
                    SubjectName = reader.GetString(3),
                    Title = reader.GetString(4),
                    Instructions = reader.GetString(5),
                    TargetSection = reader.IsDBNull(6) ? "" : reader.GetString(6),
                    DueAt = reader.GetDateTime(7),
                    RequiresFile = !reader.IsDBNull(8) && reader.GetBoolean(8),
                    CreatedByUserId = reader.GetInt32(9),
                    CreatedByName = reader.GetString(10),
                    CreatedAt = reader.GetDateTime(11),
                    Section = reader.GetString(12)
                };

                TaskSubmission? submission = null;
                if (!reader.IsDBNull(13))
                {
                    submission = new TaskSubmission
                    {
                        SubmissionId = reader.GetInt32(13),
                        TaskId = task.TaskId,
                        StudentId = LinkedStudentId,
                        ResponseText = reader.IsDBNull(14) ? "" : reader.GetString(14),
                        FilePath = reader.GetString(15),
                        OriginalFileName = reader.GetString(16),
                        SubmittedAt = reader.GetDateTime(17),
                        SubmissionStatus = reader.GetString(18)
                    };
                }

                items.Add(new StudentTaskItem
                {
                    Task = task,
                    Submission = submission
                });
            }
            reader.Close();

            StudentTasks = items;
            foreach (StudentTaskItem item in StudentTasks)
            {
                if (item.Submission != null)
                {
                    item.Submission.Attachments = LoadSubmissionAttachments(conn, item.Submission.SubmissionId, item.Submission.FilePath, item.Submission.OriginalFileName);
                }
            }

            CalculateStudentTaskSummary();
        }

        private void CalculateStudentTaskSummary()
        {
            PendingTaskCount = 0;
            DueTodayCount = 0;
            DueThisWeekCount = 0;
            DueNextWeekCount = 0;
            DueLaterCount = 0;
            NoDueDateCount = 0;
            MissingTaskCount = 0;
            DoneTaskCount = 0;

            DateTime today = DateTime.Today;
            int mondayOffset = ((int)today.DayOfWeek + 6) % 7;
            DateTime startOfWeek = today.AddDays(-mondayOffset);
            DateTime endOfWeek = startOfWeek.AddDays(6);
            DateTime nextWeekStart = endOfWeek.AddDays(1);
            DateTime nextWeekEnd = nextWeekStart.AddDays(6);

            foreach (StudentTaskItem item in StudentTasks)
            {
                if (item.Submission != null)
                {
                    DoneTaskCount++;
                    continue;
                }

                PendingTaskCount++;
                DateTime dueDate = item.Task.DueAt;

                if (dueDate == default)
                {
                    NoDueDateCount++;
                    continue;
                }

                if (dueDate.Date < today)
                {
                    MissingTaskCount++;
                }
                else if (dueDate.Date == today)
                {
                    DueTodayCount++;
                }
                else if (dueDate.Date <= endOfWeek)
                {
                    DueThisWeekCount++;
                }
                else if (dueDate.Date >= nextWeekStart && dueDate.Date <= nextWeekEnd)
                {
                    DueNextWeekCount++;
                }
                else
                {
                    DueLaterCount++;
                }
            }
        }

        private void LoadStudentSubjects(MySqlConnection conn)
        {
            StudentSubjects.Clear();

            string sql = @"
                SELECT sub.subject_id, sub.subject_code, sub.subject_name, COALESCE(ss.section, ''),
                       COUNT(DISTINCT t.task_id) AS task_count
                FROM subject_students ss
                JOIN subjects sub ON sub.subject_id = ss.subject_id
                LEFT JOIN assignment_tasks t
                    ON t.subject_id = ss.subject_id
                   AND (t.target_section = '' OR t.target_section = ss.section)
                WHERE ss.student_id = @studentId
                  AND ss.is_active = 1
                GROUP BY sub.subject_id, sub.subject_code, sub.subject_name, ss.section
                ORDER BY sub.subject_code, ss.section";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", LinkedStudentId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                StudentSubjects.Add(new StudentTaskSubjectItem
                {
                    SubjectId = reader.GetInt32(0),
                    SubjectCode = reader.GetString(1),
                    SubjectName = reader.GetString(2),
                    Section = reader.GetString(3),
                    TaskCount = reader.IsDBNull(4) ? 0 : reader.GetInt32(4)
                });
            }
        }

        private void LoadFacultySubjects(MySqlConnection conn)
        {
            SubjectOptions.Clear();
            SubjectSectionOptions.Clear();
            SubjectSections.Clear();
            string sql = UserRole == "Admin"
                ? "SELECT subject_id, subject_code, subject_name FROM subjects ORDER BY subject_code"
                : "SELECT subject_id, subject_code, subject_name FROM subjects WHERE faculty_id = @facultyId ORDER BY subject_code";

            using MySqlCommand cmd = new(sql, conn);
            if (UserRole != "Admin")
            {
                cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            }

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                int subjectId = reader.GetInt32(0);
                SubjectOptions[subjectId] = $"{reader.GetString(1)} - {reader.GetString(2)}";
                SubjectSections[subjectId] = new List<string>();
            }
            reader.Close();

            string sectionSql = UserRole == "Admin"
                ? @"
                    SELECT sub.subject_id, sub.subject_code, sub.subject_name, COALESCE(ss.section, '')
                    FROM subjects sub
                    LEFT JOIN subject_students ss ON ss.subject_id = sub.subject_id AND ss.is_active = 1
                    GROUP BY sub.subject_id, sub.subject_code, sub.subject_name, ss.section
                    ORDER BY sub.subject_code, ss.section"
                : @"
                    SELECT sub.subject_id, sub.subject_code, sub.subject_name, COALESCE(ss.section, '')
                    FROM subjects sub
                    LEFT JOIN subject_students ss ON ss.subject_id = sub.subject_id AND ss.is_active = 1
                    WHERE sub.faculty_id = @facultyId
                    GROUP BY sub.subject_id, sub.subject_code, sub.subject_name, ss.section
                    ORDER BY sub.subject_code, ss.section";
            using MySqlCommand sectionCmd = new(sectionSql, conn);
            if (UserRole != "Admin")
            {
                sectionCmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            }

            using var sectionReader = sectionCmd.ExecuteReader();
            while (sectionReader.Read())
            {
                int subjectId = sectionReader.GetInt32(0);
                string subjectCode = sectionReader.GetString(1);
                string subjectName = sectionReader.GetString(2);
                string section = sectionReader.IsDBNull(3) ? "" : sectionReader.GetString(3);

                if (!string.IsNullOrWhiteSpace(section))
                {
                    SubjectSectionOptions[$"{subjectId}|{section}"] = $"{subjectCode} - {subjectName} | Section {section}";
                    if (!SubjectSections.ContainsKey(subjectId))
                    {
                        SubjectSections[subjectId] = new List<string>();
                    }

                    if (!SubjectSections[subjectId].Any(existing => string.Equals(existing, section, StringComparison.OrdinalIgnoreCase)))
                    {
                        SubjectSections[subjectId].Add(section);
                    }
                }
            }
        }

        private void LoadFacultyTaskReviews(MySqlConnection conn)
        {
            string sql = @"
                SELECT t.task_id, t.subject_id, sub.subject_code, sub.subject_name, t.title, t.instructions,
                       t.target_section, t.due_at, t.requires_file, t.created_by_user_id, COALESCE(u.full_name, ''), t.created_at,
                       COUNT(DISTINCT CASE WHEN t.target_section = '' OR ss.section = t.target_section THEN ss.student_id END) AS enrolled_count,
                       COUNT(DISTINCT ts.submission_id) AS submission_count
                FROM assignment_tasks t
                JOIN subjects sub ON sub.subject_id = t.subject_id
                LEFT JOIN users u ON u.user_id = t.created_by_user_id
                LEFT JOIN subject_students ss ON ss.subject_id = t.subject_id AND ss.is_active = 1
                LEFT JOIN task_submissions ts ON ts.task_id = t.task_id
                WHERE (@isAdmin = 1 OR sub.faculty_id = @facultyId)
                GROUP BY t.task_id, t.subject_id, sub.subject_code, sub.subject_name, t.title, t.instructions,
                         t.due_at, t.requires_file, t.created_by_user_id, u.full_name, t.created_at
                ORDER BY t.created_at DESC, t.due_at ASC";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@isAdmin", UserRole == "Admin" ? 1 : 0);
            cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            using var reader = cmd.ExecuteReader();

            List<FacultyTaskReviewItem> items = new();
            while (reader.Read())
            {
                items.Add(new FacultyTaskReviewItem
                {
                    Task = new AssignmentTask
                    {
                        TaskId = reader.GetInt32(0),
                        SubjectId = reader.GetInt32(1),
                        SubjectCode = reader.GetString(2),
                        SubjectName = reader.GetString(3),
                        Title = reader.GetString(4),
                        Instructions = reader.GetString(5),
                        TargetSection = reader.IsDBNull(6) ? "" : reader.GetString(6),
                        DueAt = reader.GetDateTime(7),
                        RequiresFile = !reader.IsDBNull(8) && reader.GetBoolean(8),
                        CreatedByUserId = reader.GetInt32(9),
                        CreatedByName = reader.GetString(10),
                        CreatedAt = reader.GetDateTime(11),
                        EnrolledStudentCount = reader.IsDBNull(12) ? 0 : reader.GetInt32(12),
                        SubmissionCount = reader.IsDBNull(13) ? 0 : reader.GetInt32(13)
                    }
                });
            }
            reader.Close();

            foreach (FacultyTaskReviewItem item in items)
            {
                item.Submissions = LoadSubmissionsForTask(conn, item.Task.TaskId);
            }

            FacultyTaskReviews = items;
        }

        private void LoadFacultyClassAnnouncements(MySqlConnection conn)
        {
            List<FacultyClassAnnouncementItem> items = new();
            string sql = UserRole == "Admin"
                ? @"
                    SELECT a.announcement_id, a.subject_id, sub.subject_code, sub.subject_name,
                           COALESCE(a.target_section, ''), a.title, a.body, COALESCE(a.author_name, ''), a.created_at
                    FROM announcements a
                    JOIN subjects sub ON sub.subject_id = a.subject_id
                    WHERE a.type_label = 'Class Announcement'
                    ORDER BY a.created_at DESC
                    LIMIT 12"
                : @"
                    SELECT a.announcement_id, a.subject_id, sub.subject_code, sub.subject_name,
                           COALESCE(a.target_section, ''), a.title, a.body, COALESCE(a.author_name, ''), a.created_at
                    FROM announcements a
                    JOIN subjects sub ON sub.subject_id = a.subject_id
                    WHERE a.type_label = 'Class Announcement'
                      AND sub.faculty_id = @facultyId
                    ORDER BY a.created_at DESC
                    LIMIT 12";
            using MySqlCommand cmd = new(sql, conn);
            if (UserRole != "Admin")
            {
                cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            }

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                items.Add(new FacultyClassAnnouncementItem
                {
                    AnnouncementId = reader.GetInt32(0),
                    SubjectId = reader.GetInt32(1),
                    SubjectCode = reader.GetString(2),
                    SubjectName = reader.GetString(3),
                    TargetSection = reader.GetString(4),
                    Title = reader.GetString(5),
                    Body = reader.GetString(6),
                    AuthorName = reader.GetString(7),
                    CreatedAt = reader.GetDateTime(8)
                });
            }
            reader.Close();

            foreach (FacultyClassAnnouncementItem item in items)
            {
                item.Attachments = LoadAnnouncementAttachments(conn, item.AnnouncementId);
            }

            FacultyClassAnnouncements = items;
        }

        private List<TaskSubmission> LoadSubmissionsForTask(MySqlConnection conn, int taskId)
        {
            List<TaskSubmission> submissions = new();
            string sql = @"
                SELECT ts.submission_id, ts.task_id, ts.student_id, s.student_number, s.full_name,
                       ts.response_text, COALESCE(ts.file_path, ''), ts.submitted_at, ts.submission_status,
                       COALESCE(ts.original_file_name, '')
                FROM task_submissions ts
                JOIN students s ON s.student_id = ts.student_id
                JOIN subject_students ss ON ss.student_id = s.student_id AND ss.is_active = 1
                JOIN assignment_tasks t ON t.task_id = ts.task_id AND t.subject_id = ss.subject_id
                WHERE ts.task_id = @taskId
                  AND (t.target_section = '' OR ss.section = t.target_section)
                ORDER BY ts.submitted_at DESC, s.full_name";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                submissions.Add(new TaskSubmission
                {
                    SubmissionId = reader.GetInt32(0),
                    TaskId = reader.GetInt32(1),
                    StudentId = reader.GetInt32(2),
                    StudentNumber = reader.GetString(3),
                    StudentName = reader.GetString(4),
                    ResponseText = reader.GetString(5),
                    FilePath = reader.GetString(6),
                    SubmittedAt = reader.GetDateTime(7),
                    SubmissionStatus = reader.GetString(8),
                    OriginalFileName = reader.GetString(9)
                });
            }
            reader.Close();

            foreach (TaskSubmission submission in submissions)
            {
                submission.Attachments = LoadSubmissionAttachments(conn, submission.SubmissionId, submission.FilePath, submission.OriginalFileName);
            }

            return submissions;
        }

        private TaskContext? LoadTaskContextForStudent(MySqlConnection conn, int taskId, int studentId)
        {
            string sql = @"
                SELECT t.task_id, t.subject_id, sub.subject_code, t.title, t.due_at, t.requires_file, COALESCE(t.target_section, '')
                FROM assignment_tasks t
                JOIN subjects sub ON sub.subject_id = t.subject_id
                JOIN subject_students ss
                    ON ss.subject_id = t.subject_id
                   AND ss.student_id = @studentId
                   AND ss.is_active = 1
                   AND (t.target_section = '' OR t.target_section = ss.section)
                WHERE t.task_id = @taskId
                LIMIT 1";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            return new TaskContext
            {
                TaskId = reader.GetInt32(0),
                SubjectId = reader.GetInt32(1),
                SubjectCode = reader.GetString(2),
                Title = reader.GetString(3),
                DueAt = reader.GetDateTime(4),
                RequiresFile = !reader.IsDBNull(5) && reader.GetBoolean(5),
                TargetSection = reader.IsDBNull(6) ? "" : reader.GetString(6)
            };
        }

        private bool ExistingSubmissionHasFile(MySqlConnection conn, int taskId, int studentId)
        {
            int submissionId = ResolveSubmissionId(conn, taskId, studentId);
            if (submissionId > 0)
            {
                using MySqlCommand fileCmd = new("SELECT COUNT(*) FROM task_submission_files WHERE submission_id = @submissionId", conn);
                fileCmd.Parameters.AddWithValue("@submissionId", submissionId);
                if (Convert.ToInt32(fileCmd.ExecuteScalar()) > 0)
                {
                    return true;
                }
            }

            string existingPath = LoadExistingFilePath(conn, taskId, studentId);
            return !string.IsNullOrWhiteSpace(existingPath);
        }

        private int ResolveSubmissionId(MySqlConnection conn, int taskId, int studentId)
        {
            using MySqlCommand cmd = new("SELECT submission_id FROM task_submissions WHERE task_id = @taskId AND student_id = @studentId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            object? result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }

        private string LoadExistingFilePath(MySqlConnection conn, int taskId, int studentId)
        {
            using MySqlCommand cmd = new("SELECT COALESCE(file_path, '') FROM task_submissions WHERE task_id = @taskId AND student_id = @studentId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            object? result = cmd.ExecuteScalar();
            return result?.ToString() ?? "";
        }

        private string LoadExistingOriginalFileName(MySqlConnection conn, int taskId, int studentId)
        {
            using MySqlCommand cmd = new("SELECT COALESCE(original_file_name, '') FROM task_submissions WHERE task_id = @taskId AND student_id = @studentId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            object? result = cmd.ExecuteScalar();
            return result?.ToString() ?? "";
        }

        private async Task<List<TaskSubmissionAttachment>> SaveSubmissionFilesAsync(MySqlConnection conn, int taskId, int studentId, int submissionId, List<IFormFile> uploadFiles)
        {
            string uploadsRoot = Path.Combine(_environment.WebRootPath, "uploads", "submissions", $"student-{studentId}");
            Directory.CreateDirectory(uploadsRoot);

            List<TaskSubmissionAttachment> savedFiles = new();

            foreach (IFormFile uploadFile in uploadFiles)
            {
                string originalFileName = Path.GetFileName(uploadFile.FileName ?? "");
                string extension = Path.GetExtension(originalFileName);
                string safeFileName = $"task-{taskId}-{Guid.NewGuid():N}{extension}";
                string absolutePath = Path.Combine(uploadsRoot, safeFileName);

                using FileStream stream = System.IO.File.Create(absolutePath);
                await uploadFile.CopyToAsync(stream);

                string relativePath = $"/uploads/submissions/student-{studentId}/{safeFileName}";
                string contentType = string.IsNullOrWhiteSpace(uploadFile.ContentType) ? "" : uploadFile.ContentType;

                using MySqlCommand cmd = new(@"
                    INSERT INTO task_submission_files (submission_id, file_path, original_file_name, content_type, uploaded_at)
                    VALUES (@submissionId, @filePath, @originalFileName, @contentType, NOW())", conn);
                cmd.Parameters.AddWithValue("@submissionId", submissionId);
                cmd.Parameters.AddWithValue("@filePath", relativePath);
                cmd.Parameters.AddWithValue("@originalFileName", originalFileName);
                cmd.Parameters.AddWithValue("@contentType", contentType);
                cmd.ExecuteNonQuery();

                savedFiles.Add(new TaskSubmissionAttachment
                {
                    AttachmentId = Convert.ToInt32(cmd.LastInsertedId),
                    SubmissionId = submissionId,
                    FilePath = relativePath,
                    OriginalFileName = originalFileName,
                    ContentType = contentType
                });
            }

            return savedFiles;
        }

        private async Task<List<TaskSubmissionAttachment>> SaveAnnouncementFilesAsync(MySqlConnection conn, int announcementId, List<IFormFile> uploadFiles)
        {
            string uploadsRoot = Path.Combine(_environment.WebRootPath, "uploads", "announcements", $"announcement-{announcementId}");
            Directory.CreateDirectory(uploadsRoot);

            List<TaskSubmissionAttachment> savedFiles = new();

            foreach (IFormFile uploadFile in uploadFiles)
            {
                string originalFileName = Path.GetFileName(uploadFile.FileName ?? "");
                string extension = Path.GetExtension(originalFileName);
                string safeFileName = $"announcement-{announcementId}-{Guid.NewGuid():N}{extension}";
                string absolutePath = Path.Combine(uploadsRoot, safeFileName);

                using FileStream stream = System.IO.File.Create(absolutePath);
                await uploadFile.CopyToAsync(stream);

                string relativePath = $"/uploads/announcements/announcement-{announcementId}/{safeFileName}";
                string contentType = string.IsNullOrWhiteSpace(uploadFile.ContentType) ? InferContentType(originalFileName) : uploadFile.ContentType;

                using MySqlCommand cmd = new(@"
                    INSERT INTO announcement_files (announcement_id, file_path, original_file_name, content_type, uploaded_at)
                    VALUES (@announcementId, @filePath, @originalFileName, @contentType, NOW())", conn);
                cmd.Parameters.AddWithValue("@announcementId", announcementId);
                cmd.Parameters.AddWithValue("@filePath", relativePath);
                cmd.Parameters.AddWithValue("@originalFileName", originalFileName);
                cmd.Parameters.AddWithValue("@contentType", contentType);
                cmd.ExecuteNonQuery();

                savedFiles.Add(new TaskSubmissionAttachment
                {
                    AttachmentId = Convert.ToInt32(cmd.LastInsertedId),
                    SubmissionId = announcementId,
                    FilePath = relativePath,
                    OriginalFileName = originalFileName,
                    ContentType = contentType
                });
            }

            return savedFiles;
        }

        private List<TaskSubmissionAttachment> LoadSubmissionAttachments(MySqlConnection conn, int submissionId, string legacyFilePath, string legacyOriginalFileName)
        {
            List<TaskSubmissionAttachment> attachments = new();

            using MySqlCommand cmd = new(@"
                SELECT attachment_id, submission_id, file_path, original_file_name, COALESCE(content_type, '')
                FROM task_submission_files
                WHERE submission_id = @submissionId
                ORDER BY uploaded_at ASC, attachment_id ASC", conn);
            cmd.Parameters.AddWithValue("@submissionId", submissionId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                attachments.Add(new TaskSubmissionAttachment
                {
                    AttachmentId = reader.GetInt32(0),
                    SubmissionId = reader.GetInt32(1),
                    FilePath = reader.GetString(2),
                    OriginalFileName = reader.GetString(3),
                    ContentType = reader.GetString(4)
                });
            }
            reader.Close();

            if (attachments.Count == 0 && !string.IsNullOrWhiteSpace(legacyFilePath))
            {
                attachments.Add(new TaskSubmissionAttachment
                {
                    SubmissionId = submissionId,
                    FilePath = legacyFilePath,
                    OriginalFileName = legacyOriginalFileName,
                    ContentType = InferContentType(legacyOriginalFileName)
                });
            }

            return attachments;
        }

        private List<TaskSubmissionAttachment> LoadAnnouncementAttachments(MySqlConnection conn, int announcementId)
        {
            List<TaskSubmissionAttachment> attachments = new();

            using MySqlCommand cmd = new(@"
                SELECT attachment_id, announcement_id, file_path, original_file_name, COALESCE(content_type, '')
                FROM announcement_files
                WHERE announcement_id = @announcementId
                ORDER BY uploaded_at ASC, attachment_id ASC", conn);
            cmd.Parameters.AddWithValue("@announcementId", announcementId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                attachments.Add(new TaskSubmissionAttachment
                {
                    AttachmentId = reader.GetInt32(0),
                    SubmissionId = reader.GetInt32(1),
                    FilePath = reader.GetString(2),
                    OriginalFileName = reader.GetString(3),
                    ContentType = reader.GetString(4)
                });
            }

            return attachments;
        }

        private void SyncLegacySubmissionFileColumns(MySqlConnection conn, int submissionId, string filePath, string originalFileName)
        {
            using MySqlCommand cmd = new(@"
                UPDATE task_submissions
                SET file_path = @filePath,
                    original_file_name = @originalFileName
                WHERE submission_id = @submissionId", conn);
            cmd.Parameters.AddWithValue("@submissionId", submissionId);
            cmd.Parameters.AddWithValue("@filePath", string.IsNullOrWhiteSpace(filePath) ? DBNull.Value : filePath);
            cmd.Parameters.AddWithValue("@originalFileName", string.IsNullOrWhiteSpace(originalFileName) ? DBNull.Value : originalFileName);
            cmd.ExecuteNonQuery();
        }

        private void SyncLegacyColumnsFromExistingAttachments(MySqlConnection conn, int submissionId)
        {
            List<TaskSubmissionAttachment> attachments = LoadSubmissionAttachments(conn, submissionId, "", "");
            TaskSubmissionAttachment? firstAttachment = attachments.FirstOrDefault();
            if (firstAttachment == null)
            {
                SyncLegacySubmissionFileColumns(conn, submissionId, "", "");
                return;
            }

            SyncLegacySubmissionFileColumns(conn, submissionId, firstAttachment.FilePath, firstAttachment.OriginalFileName);
        }

        private static string InferContentType(string fileName)
        {
            string extension = Path.GetExtension(fileName ?? "").ToLowerInvariant();
            return extension switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".xls" => "application/vnd.ms-excel",
                ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ".ppt" => "application/vnd.ms-powerpoint",
                ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                ".txt" => "text/plain",
                _ => "application/octet-stream"
            };
        }

        private string GetSubjectLabel(MySqlConnection conn, int subjectId, string targetSection)
        {
            using MySqlCommand cmd = new("SELECT CONCAT(subject_code, ' - ', subject_name) FROM subjects WHERE subject_id = @subjectId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            string label = cmd.ExecuteScalar()?.ToString() ?? "this subject";
            return string.IsNullOrWhiteSpace(targetSection) ? $"{label} (All Sections)" : $"{label} ({targetSection})";
        }

        private bool CanManageTasks()
        {
            string role = HttpContext.Session.GetString("UserRole") ?? "";
            return role == "Faculty" || role == "Admin";
        }

        private bool CanAccessSubject(MySqlConnection conn, int subjectId)
        {
            if ((HttpContext.Session.GetString("UserRole") ?? "") == "Admin")
            {
                return true;
            }

            using MySqlCommand cmd = new("SELECT COUNT(*) FROM subjects WHERE subject_id = @subjectId AND faculty_id = @facultyId", conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@facultyId", GetCurrentUserId());
            return Convert.ToInt32(cmd.ExecuteScalar()) > 0;
        }

        private static int GetTaskSubjectId(MySqlConnection conn, int taskId)
        {
            using MySqlCommand cmd = new("SELECT subject_id FROM assignment_tasks WHERE task_id = @taskId LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            object? result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }

        private static int GetClassAnnouncementSubjectId(MySqlConnection conn, int announcementId)
        {
            using MySqlCommand cmd = new(@"
                SELECT COALESCE(subject_id, 0)
                FROM announcements
                WHERE announcement_id = @announcementId
                  AND type_label = 'Class Announcement'
                LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@announcementId", announcementId);
            object? result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }

        private static List<string> LoadTaskFilePaths(MySqlConnection conn, int taskId)
        {
            List<string> paths = new();
            using MySqlCommand cmd = new(@"
                SELECT tsf.file_path
                FROM task_submission_files tsf
                JOIN task_submissions ts ON ts.submission_id = tsf.submission_id
                WHERE ts.task_id = @taskId
                UNION
                SELECT file_path
                FROM task_submissions
                WHERE task_id = @taskId
                  AND file_path IS NOT NULL
                  AND file_path <> ''", conn);
            cmd.Parameters.AddWithValue("@taskId", taskId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                paths.Add(reader.GetString(0));
            }

            return paths;
        }

        private static List<string> LoadAnnouncementFilePaths(MySqlConnection conn, int announcementId)
        {
            List<string> paths = new();
            using MySqlCommand cmd = new("SELECT file_path FROM announcement_files WHERE announcement_id = @announcementId", conn);
            cmd.Parameters.AddWithValue("@announcementId", announcementId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                paths.Add(reader.GetString(0));
            }

            return paths;
        }

        private void DeleteStoredFiles(IEnumerable<string> relativePaths)
        {
            string webRoot = Path.GetFullPath(_environment.WebRootPath);
            foreach (string relativePath in relativePaths.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct())
            {
                string normalizedPath = relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.GetFullPath(Path.Combine(webRoot, normalizedPath));
                if (!fullPath.StartsWith(webRoot, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }
        }

        private int ResolveLinkedStudentId(MySqlConnection conn)
        {
            string email = HttpContext.Session.GetString("UserEmail") ?? "";
            if (string.IsNullOrWhiteSpace(email))
            {
                return 0;
            }

            using MySqlCommand cmd = new("SELECT student_id FROM students WHERE email = @email LIMIT 1", conn);
            cmd.Parameters.AddWithValue("@email", email);
            object? result = cmd.ExecuteScalar();
            return result == null || result == DBNull.Value ? 0 : Convert.ToInt32(result);
        }

        private int GetCurrentUserId()
        {
            return int.TryParse(HttpContext.Session.GetString("UserId"), out int userId) ? userId : 0;
        }

        private static void EnsureSupportingTables(MySqlConnection conn)
        {
            EnsureSubjectStudentTable(conn);
            AcademicFeatureSupport.EnsureFeatureTables(conn);
            EnsureAnnouncementsTable(conn);
            EnsureAnnouncementFilesTable(conn);
        }

        private static void EnsureSubjectStudentTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS subject_students (
                    subject_student_id INT PRIMARY KEY AUTO_INCREMENT,
                    subject_id INT NOT NULL,
                    student_id INT NOT NULL,
                    section VARCHAR(50) NOT NULL DEFAULT '',
                    is_active TINYINT(1) NOT NULL DEFAULT 1,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    UNIQUE KEY uk_subject_student (subject_id, student_id),
                    CONSTRAINT fk_subject_students_subject FOREIGN KEY (subject_id) REFERENCES subjects(subject_id),
                    CONSTRAINT fk_subject_students_student FOREIGN KEY (student_id) REFERENCES students(student_id)
                )";
            using MySqlCommand createCmd = new(createSql, conn);
            createCmd.ExecuteNonQuery();
        }

        private static void EnsureAnnouncementsTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS announcements (
                    announcement_id INT PRIMARY KEY AUTO_INCREMENT,
                    title VARCHAR(160) NOT NULL,
                    body TEXT NOT NULL,
                    type_label VARCHAR(30) NOT NULL DEFAULT 'Announcement',
                    status VARCHAR(30) NOT NULL DEFAULT 'Pending Approval',
                    author_user_id INT NOT NULL,
                    author_name VARCHAR(120) NOT NULL DEFAULT '',
                    author_role VARCHAR(20) NOT NULL DEFAULT '',
                    reviewer_name VARCHAR(120) NULL,
                    reviewer_note VARCHAR(255) NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    reviewed_at DATETIME NULL,
                    published_at DATETIME NULL,
                    subject_id INT NULL,
                    target_section VARCHAR(50) NOT NULL DEFAULT ''
                )";
            using MySqlCommand createCmd = new(createSql, conn);
            createCmd.ExecuteNonQuery();

            EnsureAnnouncementsColumn(conn, "subject_id", "ALTER TABLE announcements ADD COLUMN subject_id INT NULL AFTER published_at");
            EnsureAnnouncementsColumn(conn, "target_section", "ALTER TABLE announcements ADD COLUMN target_section VARCHAR(50) NOT NULL DEFAULT '' AFTER subject_id");
        }

        private static void EnsureAnnouncementsColumn(MySqlConnection conn, string columnName, string alterSql)
        {
            string checkSql = @"
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'announcements'
                  AND COLUMN_NAME = @columnName";
            using MySqlCommand checkCmd = new(checkSql, conn);
            checkCmd.Parameters.AddWithValue("@columnName", columnName);
            if (Convert.ToInt32(checkCmd.ExecuteScalar()) == 0)
            {
                using MySqlCommand alterCmd = new(alterSql, conn);
                alterCmd.ExecuteNonQuery();
            }
        }

        private static void EnsureAnnouncementFilesTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS announcement_files (
                    attachment_id INT PRIMARY KEY AUTO_INCREMENT,
                    announcement_id INT NOT NULL,
                    file_path VARCHAR(255) NOT NULL,
                    original_file_name VARCHAR(255) NOT NULL,
                    content_type VARCHAR(120) NOT NULL DEFAULT '',
                    uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT fk_announcement_files_announcement FOREIGN KEY (announcement_id) REFERENCES announcements(announcement_id)
                )";
            using MySqlCommand cmd = new(createSql, conn);
            cmd.ExecuteNonQuery();
        }

        private sealed class TaskContext
        {
            public int TaskId { get; set; }
            public int SubjectId { get; set; }
            public string SubjectCode { get; set; } = "";
            public string Title { get; set; } = "";
            public DateTime DueAt { get; set; }
            public bool RequiresFile { get; set; }
            public string TargetSection { get; set; } = "";
        }

        private static bool TryParseSubjectSectionKey(string? subjectSectionKey, out int subjectId, out string targetSection)
        {
            subjectId = 0;
            targetSection = "";

            if (string.IsNullOrWhiteSpace(subjectSectionKey))
            {
                return false;
            }

            string[] parts = subjectSectionKey.Split('|', 2);
            if (parts.Length == 0 || !int.TryParse(parts[0], out subjectId) || subjectId <= 0)
            {
                return false;
            }

            targetSection = parts.Length > 1 ? (parts[1] ?? "").Trim() : "";
            return true;
        }
    }
}
