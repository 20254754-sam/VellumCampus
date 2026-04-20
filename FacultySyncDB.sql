-- FacultySync Database Setup
-- Run this in MySQL Workbench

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
('2024-0001', 'Juan Dela Cruz', 'juan@student.edu', 'BSIT', 2, 'A'),
('2024-0002', 'Maria Clara', 'maria@student.edu', 'BSCS', 3, 'B'),
('2024-0003', 'Jose Rizal', 'jose@student.edu', 'BSIT', 1, 'A'),
('2024-0004', 'Gabriela Silang', 'gabriela@student.edu', 'BSCS', 2, 'B'),
('2024-0005', 'Andres Bonifacio', 'andres@student.edu', 'BSIT', 3, 'A');

-- Sample Subjects
INSERT INTO subjects (subject_code, subject_name, faculty_id)
VALUES 
('DBMWEB1', 'Database Management and Web Systems', 2),
('PROG101', 'Introduction to Programming', 2),
('WEBDEV2', 'Web Development 2', 3);
