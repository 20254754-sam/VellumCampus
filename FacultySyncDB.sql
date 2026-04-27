CREATE DATABASE FacultySyncDB;
USE FacultySyncDB;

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
    section VARCHAR(20),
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

-- Sample data: Admin user (password: admin123)
INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Admin User', 'admin@facultysync.edu', 'admin123', 'Admin');

-- Sample Faculty
INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Prof. Samem Inidal', 'sinidal@facultysync.edu', 'faculty123', 'Faculty');

INSERT INTO users (full_name, email, password_hash, role)
VALUES ('Prof. Bon Charog', 'bcharog@facultysync.edu', 'faculty123', 'Faculty');



-- Sample Students
INSERT INTO students (student_number, full_name, email, course, year_level, section)
VALUES 
('2026-0001', 'Gabriel Abayon', 'gabayon@student.edu', 'BSIT', 1, 'IDA3'),
('2026-0002', 'Dwayne Seguin', 'dseguin@student.edu', 'BSIT', 1, 'IDA3'),
('2026-0003', 'Benedick Aguinalde', 'baguinalde@student.edu', 'BSIT', 1, 'IDA3'),
('2026-0004', 'Kenjeiro Banta', 'kbanta@student.edu', 'BSIT', 1, 'IDA4'),
('2026-0005', 'Dexter Serape', 'dserape@student.edu', 'BSIT', 1, 'IDA4'),
('2026-0006', 'Renato Abad', 'rabad@student.edu', 'BSIT', 2, 'IAA6'),
('2026-0007', 'Martin Ballocanag', 'mballocana@student.edu', 'BSIT', 2, 'IAA6'),
('2026-0008', 'Arron Villamor', 'avillamor@student.edu', 'BSIT', 2, 'IAA6'),
('2026-0009', 'Bryant Mercules', 'bmercules@student.edu', 'BSIT', 2, 'IAA5'),
('2026-0010', 'Junel Cayas', 'jcayas@student.edu', 'BSIT', 2, 'IAA5'),
('2026-0011', 'John Carl Cimatu', 'jccimatu@student.edu', 'BSIT', 3, 'IOA1'),
('2026-0012', 'Richard Kungo', 'rkungo@student.edu', 'BSIT', 3, 'IOA1'),
('2026-0013', 'Branden Edoc', 'bedoc@student.edu', 'BSIT', 3, 'I0A1'),
('2026-0014', 'Riana Allan', 'rallan@student.edu', 'BSIT', 3, 'IOA2'),
('2026-0015', 'Maria Isabel Opeña', 'miopena@student.edu', 'BSIT', 3, 'IOA2');

-- Sample Student Users
INSERT INTO users (full_name, email, password_hash, role)
VALUES
('Gabriel Abayon', 'gabayon@student.edu', 'student123', 'Student'),
('Maria Isabel Opeña', 'miopena@student.edu', 'student456', 'Student');

-- Sample Subjects
INSERT INTO subjects (subject_code, subject_name, faculty_id)
VALUES 
('DBMWEB1', 'Database Management and Web Systems', 2),
('DBMWEB2', 'Database Management and Web Systems', 2),
('PROGIT1', 'Introduction to Programming 1', 2),
('PROGIT2', 'Introduction to Programming 2', 3),
('WEBDEV1', 'Web Development 1', 3),
('WEBDEV2', 'Web Development 2', 3);

select * from students;
select * from users;
-- drop database FacultySyncDB;