CREATE DATABASE VellumCampusDB;
USE VellumCampusDB;

-- Users table (Faculty, Admin, Students)
CREATE TABLE users (
    user_id INT PRIMARY KEY AUTO_INCREMENT,
    full_name VARCHAR(100) NOT NULL,
    email VARCHAR(100) NOT NULL UNIQUE,
    password_hash VARCHAR(255) NOT NULL,
    role VARCHAR(20) NOT NULL DEFAULT 'Student',
    created_at DATETIME DEFAULT CURRENT_TIMESTAMP
);

-- Students table
CREATE TABLE students (
    student_id INT PRIMARY KEY AUTO_INCREMENT,
    student_number VARCHAR(20) NOT NULL UNIQUE,
    full_name VARCHAR(100) NOT NULL,
    email VARCHAR(100),
    course VARCHAR(50),
    year_level INT,
    status VARCHAR(20) DEFAULT 'Active'
);

-- Subjects table
CREATE TABLE subjects (
    subject_id INT PRIMARY KEY AUTO_INCREMENT,
    subject_code VARCHAR(20) NOT NULL,
    subject_name VARCHAR(100) NOT NULL,
    faculty_id INT,
    FOREIGN KEY (faculty_id) REFERENCES users(user_id)
);

-- Subject enrollment table
CREATE TABLE subject_students (
    subject_student_id INT PRIMARY KEY AUTO_INCREMENT,
    subject_id INT NOT NULL,
    student_id INT NOT NULL,
    section VARCHAR(50) NOT NULL DEFAULT '',
    is_active TINYINT(1) NOT NULL DEFAULT 1,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uk_subject_student (subject_id, student_id),
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id),
    FOREIGN KEY (student_id) REFERENCES students(student_id)
);

-- Enrollment request workflow table
CREATE TABLE enrollment_requests (
    request_id INT PRIMARY KEY AUTO_INCREMENT,
    student_id INT NOT NULL,
    subject_id INT NOT NULL,
    desired_section VARCHAR(10) NOT NULL,
    faculty_status VARCHAR(20) NOT NULL DEFAULT 'Pending',
    admin_status VARCHAR(20) NOT NULL DEFAULT 'Waiting',
    overall_status VARCHAR(30) NOT NULL DEFAULT 'Pending Faculty',
    faculty_notes VARCHAR(255) NULL,
    admin_notes VARCHAR(255) NULL,
    requested_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    faculty_reviewed_at DATETIME NULL,
    admin_reviewed_at DATETIME NULL,
    FOREIGN KEY (student_id) REFERENCES students(student_id),
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id)
);

-- Grades table
CREATE TABLE grades (
    grade_id INT PRIMARY KEY AUTO_INCREMENT,
    student_id INT NOT NULL,
    subject_id INT NOT NULL,
    prelim DECIMAL(5,2),
    midterm DECIMAL(5,2),
    finals DECIMAL(5,2),
    final_grade DECIMAL(5,2),
    remarks VARCHAR(20),
    FOREIGN KEY (student_id) REFERENCES students(student_id),
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id)
);

-- Attendance table
CREATE TABLE attendance (
    attendance_id INT PRIMARY KEY AUTO_INCREMENT,
    student_id INT NOT NULL,
    subject_id INT NOT NULL,
    attendance_date DATE NOT NULL,
    status VARCHAR(10) NOT NULL DEFAULT 'Present',
    FOREIGN KEY (student_id) REFERENCES students(student_id),
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id)
);

-- Assignment tasks table
CREATE TABLE assignment_tasks (
    task_id INT PRIMARY KEY AUTO_INCREMENT,
    subject_id INT NOT NULL,
    target_section VARCHAR(50) NOT NULL DEFAULT '',
    title VARCHAR(160) NOT NULL,
    instructions TEXT NOT NULL,
    due_at DATETIME NOT NULL,
    requires_file TINYINT(1) NOT NULL DEFAULT 0,
    created_by_user_id INT NOT NULL,
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id),
    FOREIGN KEY (created_by_user_id) REFERENCES users(user_id)
);

-- Student task submissions table
CREATE TABLE task_submissions (
    submission_id INT PRIMARY KEY AUTO_INCREMENT,
    task_id INT NOT NULL,
    student_id INT NOT NULL,
    response_text TEXT NOT NULL,
    file_path VARCHAR(255) NULL,
    original_file_name VARCHAR(255) NULL,
    submitted_at DATETIME NOT NULL,
    submission_status VARCHAR(20) NOT NULL,
    UNIQUE KEY uk_task_submission (task_id, student_id),
    FOREIGN KEY (task_id) REFERENCES assignment_tasks(task_id),
    FOREIGN KEY (student_id) REFERENCES students(student_id)
);

-- Task submission attachments table
CREATE TABLE task_submission_files (
    attachment_id INT PRIMARY KEY AUTO_INCREMENT,
    submission_id INT NOT NULL,
    file_path VARCHAR(255) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    content_type VARCHAR(120) NOT NULL DEFAULT '',
    uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (submission_id) REFERENCES task_submissions(submission_id)
);

-- Announcements table
CREATE TABLE announcements (
    announcement_id INT PRIMARY KEY AUTO_INCREMENT,
    title VARCHAR(160) NOT NULL,
    body TEXT NOT NULL,
    type_label VARCHAR(30) NOT NULL DEFAULT 'Announcement',
    status VARCHAR(30) NOT NULL DEFAULT 'Pending Approval',
    author_user_id INT NOT NULL,
    author_name VARCHAR(120) NOT NULL DEFAULT '',
    author_role VARCHAR(20) NOT NULL DEFAULT '',
    reviewer_name VARCHAR(120) NOT NULL DEFAULT '',
    reviewer_note VARCHAR(255) NOT NULL DEFAULT '',
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    reviewed_at DATETIME NULL,
    published_at DATETIME NULL,
    subject_id INT NULL,
    target_section VARCHAR(50) NOT NULL DEFAULT '',
    FOREIGN KEY (author_user_id) REFERENCES users(user_id),
    FOREIGN KEY (subject_id) REFERENCES subjects(subject_id)
);

-- Class announcement attachments table
CREATE TABLE announcement_files (
    attachment_id INT PRIMARY KEY AUTO_INCREMENT,
    announcement_id INT NOT NULL,
    file_path VARCHAR(255) NOT NULL,
    original_file_name VARCHAR(255) NOT NULL,
    content_type VARCHAR(120) NOT NULL DEFAULT '',
    uploaded_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (announcement_id) REFERENCES announcements(announcement_id)
);

-- Student notifications table
CREATE TABLE notifications (
    notification_id INT PRIMARY KEY AUTO_INCREMENT,
    student_id INT NOT NULL,
    title VARCHAR(160) NOT NULL,
    message TEXT NOT NULL,
    type VARCHAR(40) NOT NULL,
    is_read TINYINT(1) NOT NULL DEFAULT 0,
    related_url VARCHAR(255) NOT NULL DEFAULT '',
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY (student_id) REFERENCES students(student_id)
);

-- Sample data: Admin user (password: admin123)
INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Admin User', 'admin@vellcamp.edu', 'admin123', 'Admin');

-- Sample Faculty
INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Prof. Samem Inidal', 'sinidal@vellcamp.edu', 'faculty123', 'Faculty');

INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Prof. Bon Charog', 'bcharog@vellcamp.edu', 'faculty123', 'Faculty');

-- Sample Students
INSERT INTO students (student_number, full_name, email, course, year_level)
VALUES
('2026-0001', 'Gabriel Abayon', 'gabayon@vellcamp.edu', 'BSIT', 1),
('2026-0002', 'Dwayne Seguin', 'dseguin@vellcamp.edu', 'BSIT', 1),
('2026-0003', 'Benedick Aguinalde', 'baguinalde@vellcamp.edu', 'BSIT', 1),
('2026-0004', 'Kenjeiro Banta', 'kbanta@vellcamp.edu', 'BSIT', 1),
('2026-0005', 'Dexter Serape', 'dserape@vellcamp.edu', 'BSIT', 1),
('2026-0006', 'Renato Abad', 'rabad@vellcamp.edu', 'BSIT', 2),
('2026-0007', 'Martin Ballocanag', 'mballocana@vellcamp.edu', 'BSIT', 2),
('2026-0008', 'Arron Villamor', 'avillamor@vellcamp.edu', 'BSIT', 2),
('2026-0009', 'Bryant Mercules', 'bmercules@vellcamp.edu', 'BSIT', 2),
('2026-0010', 'Junel Cayas', 'jcayas@vellcamp.edu', 'BSIT', 2),
('2026-0011', 'John Carl Cimatu', 'jccimatu@vellcamp.edu', 'BSIT', 3),
('2026-0012', 'Richard Kungo', 'rkungo@vellcamp.edu', 'BSIT', 3),
('2026-0013', 'Branden Edoc', 'bedoc@vellcamp.edu', 'BSIT', 3),
('2026-0014', 'Riana Allan', 'rallan@vellcamp.edu', 'BSIT', 3),
('2026-0015', 'Maria Isabel Opena', 'miopena@vellcamp.edu', 'BSIT', 3);

-- Sample Student Users
INSERT INTO users (full_name, email, password_hash, role)
VALUES
('Gabriel Abayon', 'gabayon@vellcamp.edu', 'student123', 'Student'),
('Maria Isabel Opena', 'miopena@vellcamp.edu', 'student456', 'Student');

-- Sample Subjects
INSERT INTO subjects (subject_code, subject_name, faculty_id)
VALUES
('DBMWEB1', 'Database Management and Web Systems', 2),
('DBMWEB2', 'Database Management and Web Systems', 2),
('PROGIT1', 'Introduction to Programming 1', 2),
('PROGIT2', 'Introduction to Programming 2', 3),
('WEBDEV1', 'Web Development 1', 3),
('WEBDEV2', 'Web Development 2', 3);

-- Sample subject enrollments with subject-specific sections
INSERT INTO subject_students (subject_id, student_id, section, is_active)
VALUES
(1, 1, 'IDA1', 1),
(1, 2, 'IDA1', 1),
(1, 3, 'IDA2', 1),
(1, 4, 'IDA2', 1),
(1, 5, 'IDA3', 1),
(2, 6, 'DBM1', 1),
(2, 7, 'DBM1', 1),
(2, 8, 'DBM2', 1),
(2, 9, 'DBM2', 1),
(2, 10, 'DBM3', 1),
(3, 11, 'PRO1', 1),
(3, 12, 'PRO1', 1),
(3, 13, 'PRO2', 1),
(4, 14, 'PRO1', 1),
(4, 15, 'PRO2', 1);

-- Section choices for new requests use IDA1/IDA2/IDA3 for DBMWEB1,
-- then the first three letters of the subject code plus 1/2/3 for the other subjects.

select * from students;
select * from users;
select * from subject_students;
select * from enrollment_requests;
-- drop database VellumCampusDB;
