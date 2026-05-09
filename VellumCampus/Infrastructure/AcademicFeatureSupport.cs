using MySql.Data.MySqlClient;

namespace VellumCampus.Infrastructure
{
    public static class AcademicFeatureSupport
    {
        public static void EnsureAssignmentTasksTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS assignment_tasks (
                    task_id INT PRIMARY KEY AUTO_INCREMENT,
                    subject_id INT NOT NULL,
                    target_section VARCHAR(50) NOT NULL DEFAULT '',
                    title VARCHAR(160) NOT NULL,
                    instructions TEXT NOT NULL,
                    due_at DATETIME NOT NULL,
                    requires_file TINYINT(1) NOT NULL DEFAULT 0,
                    created_by_user_id INT NOT NULL,
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT fk_assignment_tasks_subject FOREIGN KEY (subject_id) REFERENCES subjects(subject_id),
                    CONSTRAINT fk_assignment_tasks_user FOREIGN KEY (created_by_user_id) REFERENCES users(user_id)
                )";
            using MySqlCommand cmd = new(createSql, conn);
            cmd.ExecuteNonQuery();

            string addSectionColumnSql = @"
                SELECT COUNT(*)
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME = 'assignment_tasks'
                  AND COLUMN_NAME = 'target_section'";
            using MySqlCommand checkCmd = new(addSectionColumnSql, conn);
            if (Convert.ToInt32(checkCmd.ExecuteScalar()) == 0)
            {
                using MySqlCommand alterCmd = new("ALTER TABLE assignment_tasks ADD COLUMN target_section VARCHAR(50) NOT NULL DEFAULT '' AFTER subject_id", conn);
                alterCmd.ExecuteNonQuery();
            }
        }

        public static void EnsureTaskSubmissionsTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS task_submissions (
                    submission_id INT PRIMARY KEY AUTO_INCREMENT,
                    task_id INT NOT NULL,
                    student_id INT NOT NULL,
                    response_text TEXT NOT NULL,
                    file_path VARCHAR(255) NULL,
                    original_file_name VARCHAR(255) NULL,
                    submitted_at DATETIME NOT NULL,
                    submission_status VARCHAR(20) NOT NULL,
                    UNIQUE KEY uk_task_submission (task_id, student_id),
                    CONSTRAINT fk_task_submissions_task FOREIGN KEY (task_id) REFERENCES assignment_tasks(task_id),
                    CONSTRAINT fk_task_submissions_student FOREIGN KEY (student_id) REFERENCES students(student_id)
                )";
            using MySqlCommand cmd = new(createSql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureTaskSubmissionFilesTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS task_submission_files (
                    attachment_id INT PRIMARY KEY AUTO_INCREMENT,
                    submission_id INT NOT NULL,
                    file_path VARCHAR(255) NOT NULL,
                    original_file_name VARCHAR(255) NOT NULL,
                    content_type VARCHAR(120) NOT NULL DEFAULT '',
                    uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT fk_task_submission_files_submission FOREIGN KEY (submission_id) REFERENCES task_submissions(submission_id)
                )";
            using MySqlCommand cmd = new(createSql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureNotificationsTable(MySqlConnection conn)
        {
            string createSql = @"
                CREATE TABLE IF NOT EXISTS notifications (
                    notification_id INT PRIMARY KEY AUTO_INCREMENT,
                    student_id INT NOT NULL,
                    title VARCHAR(160) NOT NULL,
                    message TEXT NOT NULL,
                    type VARCHAR(40) NOT NULL,
                    is_read TINYINT(1) NOT NULL DEFAULT 0,
                    related_url VARCHAR(255) NOT NULL DEFAULT '',
                    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    CONSTRAINT fk_notifications_student FOREIGN KEY (student_id) REFERENCES students(student_id)
                )";
            using MySqlCommand cmd = new(createSql, conn);
            cmd.ExecuteNonQuery();
        }

        public static void EnsureFeatureTables(MySqlConnection conn)
        {
            EnsureAssignmentTasksTable(conn);
            EnsureTaskSubmissionsTable(conn);
            EnsureTaskSubmissionFilesTable(conn);
            EnsureNotificationsTable(conn);
        }

        public static void CreateNotification(MySqlConnection conn, int studentId, string title, string message, string type, string relatedUrl)
        {
            string sql = @"
                INSERT INTO notifications (student_id, title, message, type, is_read, related_url, created_at)
                VALUES (@studentId, @title, @message, @type, 0, @relatedUrl, NOW())";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@studentId", studentId);
            cmd.Parameters.AddWithValue("@title", title);
            cmd.Parameters.AddWithValue("@message", message);
            cmd.Parameters.AddWithValue("@type", type);
            cmd.Parameters.AddWithValue("@relatedUrl", relatedUrl ?? "");
            cmd.ExecuteNonQuery();
        }

        public static void NotifyStudentsInSubject(MySqlConnection conn, int subjectId, string targetSection, string title, string message, string type, string relatedUrl)
        {
            string sql = @"
                SELECT student_id
                FROM subject_students
                WHERE subject_id = @subjectId
                  AND is_active = 1
                  AND (@targetSection = '' OR section = @targetSection)";
            using MySqlCommand cmd = new(sql, conn);
            cmd.Parameters.AddWithValue("@subjectId", subjectId);
            cmd.Parameters.AddWithValue("@targetSection", targetSection ?? "");
            using var reader = cmd.ExecuteReader();
            List<int> studentIds = new();
            while (reader.Read())
            {
                studentIds.Add(reader.GetInt32(0));
            }
            reader.Close();

            foreach (int studentId in studentIds.Distinct())
            {
                CreateNotification(conn, studentId, title, message, type, relatedUrl);
            }
        }

        public static void UpsertAttendanceFromOnTimeSubmission(MySqlConnection conn, int studentId, int subjectId, DateTime attendanceDate)
        {
            string selectSql = @"
                SELECT attendance_id, status
                FROM attendance
                WHERE student_id = @studentId
                  AND subject_id = @subjectId
                  AND attendance_date = @attendanceDate
                LIMIT 1";
            using MySqlCommand selectCmd = new(selectSql, conn);
            selectCmd.Parameters.AddWithValue("@studentId", studentId);
            selectCmd.Parameters.AddWithValue("@subjectId", subjectId);
            selectCmd.Parameters.AddWithValue("@attendanceDate", attendanceDate.Date);

            int attendanceId = 0;
            string existingStatus = "";
            using (var reader = selectCmd.ExecuteReader())
            {
                if (reader.Read())
                {
                    attendanceId = reader.GetInt32(0);
                    existingStatus = reader.IsDBNull(1) ? "" : reader.GetString(1);
                }
            }

            if (attendanceId == 0)
            {
                using MySqlCommand insertCmd = new(@"
                    INSERT INTO attendance (student_id, subject_id, attendance_date, status)
                    VALUES (@studentId, @subjectId, @attendanceDate, 'Present')", conn);
                insertCmd.Parameters.AddWithValue("@studentId", studentId);
                insertCmd.Parameters.AddWithValue("@subjectId", subjectId);
                insertCmd.Parameters.AddWithValue("@attendanceDate", attendanceDate.Date);
                insertCmd.ExecuteNonQuery();
                return;
            }

            if (string.Equals(existingStatus, "Excused", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(existingStatus, "Present", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            using MySqlCommand updateCmd = new("UPDATE attendance SET status = 'Present' WHERE attendance_id = @attendanceId", conn);
            updateCmd.Parameters.AddWithValue("@attendanceId", attendanceId);
            updateCmd.ExecuteNonQuery();
        }
    }
}
