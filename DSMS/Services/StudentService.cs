using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class StudentService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        private void EnsurePermission()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role = Session.CurrentUser.GetRole();

            if (role != "Admin" && role != "Receptionist")
            {
                throw new UnauthorizedAccessException(
                    "You do not have permission to manage students.");
            }
        }

        public List<Student> GetMyAssignedStudents()
{
    InstructorUser instructor =
        Session.CurrentUser as InstructorUser;

    if (instructor == null ||
        instructor.GetRole() != "Instructor" ||
        instructor.UserId <= 0 ||
        instructor.InstructorId <= 0)
    {
        throw new UnauthorizedAccessException(
            "Access denied. A valid instructor account is required.");
    }

    List<Student> students = new List<Student>();

    using (var connection = db.GetConnection())
    {
        connection.Open();

        // Validate instructor account and profile
        const string authorizationSql = @"
            SELECT COUNT(*)
            FROM users u
            INNER JOIN instructors i
                ON i.instructor_id = u.instructor_id
            WHERE u.user_id = @userId
                AND u.instructor_id = @instructorId
                AND u.role = 'Instructor'
                AND u.status = 'Active'
                AND i.status = 'Active'";

        using (var command =
            new MySqlCommand(authorizationSql, connection))
        {
            command.Parameters.AddWithValue(
                "@userId", instructor.UserId);

            command.Parameters.AddWithValue(
                "@instructorId", instructor.InstructorId);

            if (Convert.ToInt32(
                command.ExecuteScalar()) != 1)
            {
                throw new UnauthorizedAccessException(
                    "Access denied. An active linked instructor account is required.");
            }
        }

        // Retrieve assigned students
        const string sql = @"
            SELECT DISTINCT
                s.student_id,
                s.full_name,
                s.phone,
                s.status
            FROM students s
            INNER JOIN enrollments e
                ON s.student_id = e.student_id
            INNER JOIN bookings b
                ON e.enrollment_id = b.enrollment_id
            INNER JOIN users u
                ON b.instructor_id = u.instructor_id
            INNER JOIN instructors i
                ON i.instructor_id = u.instructor_id
            WHERE u.user_id = @userId
                AND u.instructor_id = @instructorId
                AND u.role = 'Instructor'
                AND u.status = 'Active'
                AND i.status = 'Active'
                AND e.status = 'Active'
                AND b.status IN ('Scheduled', 'Completed')
            ORDER BY s.full_name";

        using (var command =
            new MySqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue(
                "@userId", instructor.UserId);

            command.Parameters.AddWithValue(
                "@instructorId", instructor.InstructorId);

            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    students.Add(new Student
                    {
                        StudentId =
                            reader.GetInt32("student_id"),

                        FullName =
                            reader.GetString("full_name"),

                        Phone =
                            reader.GetString("phone"),

                        Status =
                            reader.GetString("status")
                    });
                }
            }
        }
    }

    return students;
}

        public int GetMyUpcomingStudentCount()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.UserId <= 0 ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string authorizationSql = @"
            SELECT COUNT(*)
            FROM users u
            INNER JOIN instructors i
                ON i.instructor_id = u.instructor_id
            WHERE u.user_id = @userId
                AND u.instructor_id = @instructorId
                AND u.role = 'Instructor'
                AND u.status = 'Active'
                AND i.status = 'Active'";

        using (var authorizationCommand =
            new MySqlCommand(authorizationSql, connection))
        {
            authorizationCommand.Parameters.AddWithValue(
                "@userId", instructor.UserId);

            authorizationCommand.Parameters.AddWithValue(
                "@instructorId", instructor.InstructorId);

            if (Convert.ToInt32(
                authorizationCommand.ExecuteScalar()) != 1)
            {
                throw new UnauthorizedAccessException(
                    "Access denied. An active linked instructor account is required.");
            }
        }

        const string sql = @"
            SELECT COUNT(DISTINCT s.student_id)
            FROM students s
            INNER JOIN enrollments e
                ON s.student_id = e.student_id
            INNER JOIN bookings b
                ON e.enrollment_id = b.enrollment_id
            INNER JOIN users u
                ON b.instructor_id = u.instructor_id
            INNER JOIN instructors i
                ON i.instructor_id = u.instructor_id
            WHERE u.user_id = @userId
                AND u.instructor_id = @instructorId
                AND u.role = 'Instructor'
                AND u.status = 'Active'
                AND i.status = 'Active'
                AND s.status = 'Active'
                AND e.status = 'Active'
                AND b.status = 'Scheduled'
                AND (
                    b.booking_date > CURRENT_DATE()
                    OR (
                        b.booking_date = CURRENT_DATE()
                        AND b.start_time > CURRENT_TIME()
                    )
                )";

        using (var command =
            new MySqlCommand(sql, connection))
        {
            command.Parameters.AddWithValue(
                "@userId", instructor.UserId);

            command.Parameters.AddWithValue(
                "@instructorId", instructor.InstructorId);

            return Convert.ToInt32(
                command.ExecuteScalar());
        }
    }
}

        public List<Student> GetAllStudents()
        {
            EnsurePermission();

            List<Student> students = new List<Student>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        student_id,
                        full_name,
                        nic,
                        date_of_birth,
                        gender,
                        phone,
                        email,
                        address,
                        registration_date,
                        status
                    FROM students
                    ORDER BY student_id DESC";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            students.Add(new Student
                            {
                                StudentId =
                                    reader.GetInt32("student_id"),

                                FullName =
                                    reader.GetString("full_name"),

                                NIC =
                                    reader.GetString("nic"),

                                DateOfBirth =
                                    reader.GetDateTime("date_of_birth"),

                                Gender =
                                    reader.GetString("gender"),

                                Phone =
                                    reader.GetString("phone"),

                                Email =
                                    reader["email"] == DBNull.Value
                                    ? string.Empty
                                    : reader.GetString("email"),

                                Address =
                                    reader.GetString("address"),

                                RegistrationDate =
                                    reader.GetDateTime("registration_date"),

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return students;
        }

        public void RegisterStudent(Student student)
        {
            EnsurePermission();
            ValidateStudent(student);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                string query = @"INSERT INTO students
                    (full_name, nic, date_of_birth, gender, phone, email,
                     address, registration_date, status)
                    VALUES (@name, @nic, @dob, @gender, @phone, @email,
                            @address, @registered, @status)";
                using (var command = new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@name", student.FullName);
                    command.Parameters.AddWithValue("@nic", student.NIC);
                    command.Parameters.AddWithValue("@dob", student.DateOfBirth.Date);
                    command.Parameters.AddWithValue("@gender", student.Gender);
                    command.Parameters.AddWithValue("@phone", student.Phone);
                    command.Parameters.AddWithValue("@email", string.IsNullOrEmpty(student.Email) ? (object)DBNull.Value : student.Email);
                    command.Parameters.AddWithValue("@address", student.Address);
                    command.Parameters.AddWithValue("@registered", student.RegistrationDate.Date);
                    command.Parameters.AddWithValue("@status", student.Status);
                    try { command.ExecuteNonQuery(); }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                            throw new ArgumentException("This NIC is already registered.");
                        throw;
                    }
                }
            }
        }

        private void ValidateStudent(Student student)
        {
            if (student == null) throw new ArgumentException("Student details are required.");
            student.FullName = (student.FullName ?? "").Trim();
            student.NIC = (student.NIC ?? "").Trim().ToUpperInvariant();
            student.Phone = (student.Phone ?? "").Trim();
            student.Email = (student.Email ?? "").Trim();
            student.Address = (student.Address ?? "").Trim();
            if (student.FullName.Length == 0 || student.FullName.Length > 150)
                throw new ArgumentException("Enter a valid full name (maximum 150 characters).");
            if (!System.Text.RegularExpressions.Regex.IsMatch(student.NIC, @"\A(?:[0-9]{9}[VX]|[0-9]{12})\z"))
                throw new ArgumentException("Enter a valid NIC format: 9 digits and V/X, or 12 digits.");
            if (!System.Text.RegularExpressions.Regex.IsMatch(student.Phone, @"\A(?:0[0-9]{9}|\+94[0-9]{9})\z"))
                throw new ArgumentException("Enter a 10-digit local phone number or +94 followed by 9 digits.");
            if (student.DateOfBirth.Date >= DateTime.Today || student.DateOfBirth.Year < 1900)
                throw new ArgumentException("Enter a valid date of birth.");
            if (student.RegistrationDate.Date < student.DateOfBirth.Date || student.RegistrationDate.Date > DateTime.Today)
                throw new ArgumentException("Enter a valid registration date, not in the future.");
            if (student.Gender != "Male" && student.Gender != "Female" && student.Gender != "Other")
                throw new ArgumentException("Select a gender.");
            if (student.Status != "Active" && student.Status != "Inactive")
                throw new ArgumentException("Select a valid status.");
            if (student.Address.Length == 0 || student.Address.Length > 255)
                throw new ArgumentException("Enter an address (maximum 255 characters).");
            if (student.Email.Length > 0)
            {
                if (student.Email.Length > 150) throw new ArgumentException("Email is too long.");
                try
                {
                    var email = new System.Net.Mail.MailAddress(student.Email);
                    if (email.Address != student.Email || !email.Host.Contains("."))
                        throw new FormatException();
                }
                catch (FormatException) { throw new ArgumentException("Enter a valid email address."); }
            }
        }

        public void UpdateStudent(Student student)
        {
            EnsurePermission();
            ValidateStudent(student);
            if (student.StudentId <= 0) throw new ArgumentException("Select a valid student.");
            using (var connection = db.GetConnection())
            {
                connection.Open();
                string query = @"UPDATE students SET
                    full_name = @name, nic = @nic, date_of_birth = @dob,
                    gender = @gender, phone = @phone, email = @email,
                    address = @address, registration_date = @registered,
                    status = @status WHERE student_id = @id";
                using (var command = new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@id", student.StudentId);
                    command.Parameters.AddWithValue("@name", student.FullName);
                    command.Parameters.AddWithValue("@nic", student.NIC);
                    command.Parameters.AddWithValue("@dob", student.DateOfBirth.Date);
                    command.Parameters.AddWithValue("@gender", student.Gender);
                    command.Parameters.AddWithValue("@phone", student.Phone);
                    command.Parameters.AddWithValue("@email", string.IsNullOrEmpty(student.Email) ? (object)DBNull.Value : student.Email);
                    command.Parameters.AddWithValue("@address", student.Address);
                    command.Parameters.AddWithValue("@registered", student.RegistrationDate.Date);
                    command.Parameters.AddWithValue("@status", student.Status);
                    try
                    {
                        int affected = command.ExecuteNonQuery();
                        if (affected == 0)
                        {
                            using (var check = new MySqlCommand(
                                "SELECT COUNT(*) FROM students WHERE student_id = @id", connection))
                            {
                                check.Parameters.AddWithValue("@id", student.StudentId);
                                if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                                    throw new ArgumentException("Student no longer exists. Reopen the module.");
                            }
                        }
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                            throw new ArgumentException("This NIC is already registered.");
                        throw;
                    }
                }
            }
        }

        public void ChangeStudentStatus(int studentId, string expectedStatus, string newStatus)
        {
            EnsurePermission();
            if (studentId <= 0 ||
                (expectedStatus != "Active" && expectedStatus != "Inactive") ||
                (newStatus != "Active" && newStatus != "Inactive") ||
                expectedStatus == newStatus)
                throw new ArgumentException("Invalid student status change.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                const string query = @"UPDATE students SET status = @newStatus
                    WHERE student_id = @id AND status = @expectedStatus";
                using (var command = new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@id", studentId);
                    command.Parameters.AddWithValue("@expectedStatus", expectedStatus);
                    command.Parameters.AddWithValue("@newStatus", newStatus);
                    if (command.ExecuteNonQuery() != 1)
                        throw new ArgumentException("Student status has changed or the record is missing. Select the refreshed record and try again.");
                }
            }
        }


    }
}
