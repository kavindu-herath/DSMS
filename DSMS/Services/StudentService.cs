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

       public sealed class AssignedStudentsSnapshot
{
    public List<Student> Students { get; private set; }
    public int ActiveCount { get; private set; }
    public int UpcomingCount { get; private set; }

    public AssignedStudentsSnapshot(
        List<Student> students,
        int activeCount,
        int upcomingCount)
    {
        Students = students;
        ActiveCount = activeCount;
        UpcomingCount = upcomingCount;
    }
}

private void EnsureActiveInstructor(
    MySqlConnection connection,
    MySqlTransaction transaction,
    InstructorUser instructor)
{
    if (instructor == null ||
        !object.ReferenceEquals(
            Session.CurrentUser, instructor) ||
        instructor.GetRole() != "Instructor" ||
        instructor.UserId <= 0 ||
        instructor.InstructorId <= 0)
    {
        throw new UnauthorizedAccessException(
            "Invalid instructor session.");
    }

    const string sql = @"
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
        new MySqlCommand(sql, connection))
    {
        command.Transaction = transaction;

        command.Parameters.AddWithValue(
            "@userId", instructor.UserId);

        command.Parameters.AddWithValue(
            "@instructorId", instructor.InstructorId);

        if (Convert.ToInt32(
            command.ExecuteScalar()) != 1)
        {
            throw new UnauthorizedAccessException(
                "An active linked instructor account is required.");
        }
    }
}

public AssignedStudentsSnapshot GetMyStudentsSnapshot()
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

    int userId = instructor.UserId;
    int instructorId = instructor.InstructorId;

    List<Student> students =
        new List<Student>();

    int activeCount = 0;
    int upcomingCount = 0;

    using (var connection = db.GetConnection())
    {
        connection.Open();

        using (var transaction =
            connection.BeginTransaction(
                System.Data.IsolationLevel.RepeatableRead))
        {
            try
            {
                EnsureActiveInstructor(
                    connection,
                    transaction,
                    instructor);

                const string sql = @"
                    SELECT
                        s.student_id,
                        s.full_name,
                        s.phone,
                        s.status,

                        (s.status = 'Active'
                        AND EXISTS (
                            SELECT 1
                            FROM enrollments e
                            INNER JOIN bookings b
                                ON b.enrollment_id =
                                   e.enrollment_id
                            WHERE e.student_id = s.student_id
                                AND e.status = 'Active'
                                AND b.instructor_id = @instructorId
                                AND b.status IN (
                                    'Scheduled',
                                    'Completed',
                                    'Absent'
                                )
                        )) AS is_active,

                        (s.status = 'Active'
                        AND EXISTS (
                            SELECT 1
                            FROM enrollments e
                            INNER JOIN bookings b
                                ON b.enrollment_id =
                                   e.enrollment_id
                            WHERE e.student_id = s.student_id
                                AND e.status = 'Active'
                                AND b.instructor_id = @instructorId
                                AND b.status = 'Scheduled'
                                AND (
                                    b.booking_date > CURRENT_DATE()
                                    OR (
                                        b.booking_date = CURRENT_DATE()
                                        AND b.start_time > CURRENT_TIME()
                                    )
                                )
                        )) AS is_upcoming

                    FROM students s

                    WHERE EXISTS (
                        SELECT 1
                        FROM enrollments e
                        INNER JOIN bookings b
                            ON b.enrollment_id = e.enrollment_id
                        WHERE e.student_id = s.student_id
                            AND b.instructor_id = @instructorId
                            AND b.status IN (
                                'Scheduled',
                                'Completed',
                                'Absent'
                            )
                    )

                    ORDER BY s.full_name, s.student_id";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Transaction = transaction;

                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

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

                                Phone =
                                    reader["phone"] == DBNull.Value
                                    ? string.Empty
                                    : reader.GetString("phone"),

                                Status =
                                    reader.GetString("status")
                            });

                            if (Convert.ToInt32(
                                reader["is_active"]) == 1)
                            {
                                activeCount++;
                            }

                            if (Convert.ToInt32(
                                reader["is_upcoming"]) == 1)
                            {
                                upcomingCount++;
                            }
                        }
                    }
                }

                transaction.Commit();
            }
            catch
            {
                try
                {
                    transaction.Rollback();
                }
                catch
                {
                    // Preserve the original exception.
                }

                throw;
            }
        }

        // Revalidate using current database records.
        EnsureActiveInstructor(
            connection,
            null,
            instructor);

        if (!object.ReferenceEquals(
                Session.CurrentUser, instructor) ||
            instructor.UserId != userId ||
            instructor.InstructorId != instructorId)
        {
            throw new UnauthorizedAccessException(
                "Instructor session has changed.");
        }

        const string assignmentCheckSql = @"
    SELECT DISTINCT e.student_id
    FROM enrollments e
    INNER JOIN bookings b
        ON b.enrollment_id = e.enrollment_id
    WHERE b.instructor_id = @instructorId
        AND b.status IN (
            'Scheduled',
            'Completed',
            'Absent'
        )";

HashSet<int> authorizedStudentIds =
    new HashSet<int>();

using (var command =
    new MySqlCommand(
        assignmentCheckSql, connection))
{
    command.Parameters.AddWithValue(
        "@instructorId", instructorId);

    using (var reader = command.ExecuteReader())
    {
        while (reader.Read())
        {
            authorizedStudentIds.Add(
                reader.GetInt32("student_id"));
        }
    }
}

foreach (Student student in students)
{
    if (!authorizedStudentIds.Contains(
        student.StudentId))
    {
        throw new UnauthorizedAccessException(
            "Student assignment permissions have changed.");
    }
}

EnsureActiveInstructor(
    connection, null, instructor);

if (!object.ReferenceEquals(
        Session.CurrentUser, instructor) ||
    instructor.UserId != userId ||
    instructor.InstructorId != instructorId)
{
    throw new UnauthorizedAccessException(
        "Instructor session has changed.");
}

        return new AssignedStudentsSnapshot(
            students,
            activeCount,
            upcomingCount);
    }
}

public List<Student> GetMyAssignedStudents()
{
    return GetMyStudentsSnapshot().Students;
}

public int GetMyUpcomingStudentCount()
{
    return GetMyStudentsSnapshot().UpcomingCount;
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
