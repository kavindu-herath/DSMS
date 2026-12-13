using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class TrainingProgressService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        // Database-level access restrictions

        private const string AccessCondition = @"
            EXISTS
            (
                SELECT 1
                FROM users u
                WHERE u.user_id = @userId
                  AND u.role = @role
                  AND u.status = 'Active'
                  AND
                  (
                      u.role IN ('Admin', 'Receptionist')

                      OR

                      (
                          u.role = 'Instructor'
                          AND u.instructor_id = @instructorId

                          AND EXISTS
                          (
                              SELECT 1
                              FROM instructors i
                              WHERE i.instructor_id = @instructorId
                                AND i.status = 'Active'
                          )

                          AND EXISTS
                          (
                              SELECT 1
                              FROM bookings assigned
                              WHERE assigned.enrollment_id =
                                    e.enrollment_id
                                AND assigned.instructor_id =
                                    @instructorId
                                AND assigned.status IN
                                (
                                    'Scheduled',
                                    'Completed',
                                    'Absent'
                                )
                          )
                      )
                  )
            )";

        // Session permissions

        private void AddAccessParameters(MySqlCommand command)
        {
            User user = Session.CurrentUser;

            if (user == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role = user.GetRole();

            if (role != "Admin" &&
                role != "Receptionist" &&
                role != "Instructor")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            int instructorId = 0;

            if (role == "Instructor")
            {
                InstructorUser instructor =
                    user as InstructorUser;

                if (instructor == null ||
                    instructor.InstructorId <= 0)
                {
                    throw new UnauthorizedAccessException(
                        "Invalid instructor account.");
                }

                instructorId = instructor.InstructorId;
            }

            command.Parameters.AddWithValue(
                "@userId", user.UserId);

            command.Parameters.AddWithValue(
                "@role", role);

            command.Parameters.AddWithValue(
                "@instructorId", instructorId);
        }

        // Verify current database access

        private void EnsureAccess(
            MySqlConnection connection,
            int? enrollmentId)
        {
            string sql;

            if (enrollmentId.HasValue)
            {
                sql = @"
            SELECT EXISTS
            (
                SELECT 1
                FROM enrollments e
                WHERE e.enrollment_id = @enrollmentId
                AND " + AccessCondition + @"
            )";
            }
            else
            {
                sql = @"
            SELECT EXISTS
            (
                SELECT 1
                FROM users u

                WHERE u.user_id = @userId
                  AND u.role = @role
                  AND u.status = 'Active'

                  AND
                  (
                      u.role IN ('Admin', 'Receptionist')

                      OR

                      (
                          u.role = 'Instructor'
                          AND u.instructor_id = @instructorId

                          AND EXISTS
                          (
                              SELECT 1
                              FROM instructors i
                              WHERE i.instructor_id = @instructorId
                                AND i.status = 'Active'
                          )
                      )
                  )
            )";
            }

            using (var command =
                new MySqlCommand(sql, connection))
            {
                AddAccessParameters(command);

                if (enrollmentId.HasValue)
                {
                    command.Parameters.AddWithValue(
                        "@enrollmentId",
                        enrollmentId.Value);
                }

                bool hasAccess =
                    Convert.ToInt32(
                        command.ExecuteScalar()) == 1;

                if (!hasAccess)
                {
                    throw new UnauthorizedAccessException(
                        "You do not have permission to access this record.");
                }
            }
        }

        public List<Enrollment> GetEnrollments()
        {
            List<Enrollment> enrollments =
                new List<Enrollment>();

            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccess(connection, null);
                

                string sql = @"
                    SELECT
                        e.enrollment_id,
                        e.student_id,
                        e.package_id,
                        e.theory_lessons,
                        e.practical_lessons,
                        e.enrollment_date,
                        e.status,
                        s.full_name AS student_name,
                        p.package_name

                    FROM enrollments e

                    INNER JOIN students s
                        ON e.student_id = s.student_id

                    INNER JOIN packages p
                        ON e.package_id = p.package_id

                    WHERE " + AccessCondition + @"

                    ORDER BY s.full_name,
                             e.enrollment_id DESC";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    AddAccessParameters(command);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            enrollments.Add(new Enrollment
                            {
                                EnrollmentId =
                                    reader.GetInt32("enrollment_id"),

                                StudentId =
                                    reader.GetInt32("student_id"),

                                PackageId =
                                    reader.GetInt32("package_id"),

                                StudentName =
                                    reader.GetString("student_name"),

                                PackageName =
                                    reader.GetString("package_name"),

                                TheoryLessons =
                                    reader.GetInt32("theory_lessons"),

                                PracticalLessons =
                                    reader.GetInt32("practical_lessons"),

                                EnrollmentDate =
                                    reader.GetDateTime("enrollment_date"),

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return enrollments;
        }

        // Load training progress statistics

        public TrainingProgress GetProgress(int enrollmentId)
        {
            if (enrollmentId <= 0)
            {
                throw new ArgumentException(
                    "Select a valid enrollment.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccess(connection, null);

                string sql = @"
                    SELECT
                        e.enrollment_id,
                        e.student_id,
                        s.full_name AS student_name,
                        p.package_name,
                        e.status AS enrollment_status,
                        e.theory_lessons,
                        e.practical_lessons,

                        COUNT(
                            CASE
                                WHEN b.lesson_type = 'Theory'
                                AND b.status = 'Completed'
                                THEN 1
                            END
                        ) AS completed_theory,

                        COUNT(
                            CASE
                                WHEN b.lesson_type = 'Practical'
                                AND b.status = 'Completed'
                                THEN 1
                            END
                        ) AS completed_practical,

                        COUNT(
                            CASE
                                WHEN b.status = 'Scheduled'
                                THEN 1
                            END
                        ) AS scheduled_lessons,

                        COUNT(
                            CASE
                                WHEN b.status = 'Absent'
                                THEN 1
                            END
                        ) AS absent_lessons,

                        COUNT(
                            CASE
                                WHEN b.status = 'Cancelled'
                                THEN 1
                            END
                        ) AS cancelled_lessons

                    FROM enrollments e

                    INNER JOIN students s
                        ON e.student_id = s.student_id

                    INNER JOIN packages p
                        ON e.package_id = p.package_id

                    LEFT JOIN bookings b
                        ON e.enrollment_id = b.enrollment_id

                    WHERE e.enrollment_id = @enrollmentId

                    AND " + AccessCondition + @"

                    GROUP BY
                        e.enrollment_id,
                        e.student_id,
                        s.full_name,
                        p.package_name,
                        e.status,
                        e.theory_lessons,
                        e.practical_lessons";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    AddAccessParameters(command);

                    command.Parameters.AddWithValue(
                        "@enrollmentId", enrollmentId);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new TrainingProgress
                            {
                                EnrollmentId =
                                    reader.GetInt32("enrollment_id"),

                                StudentId =
                                    reader.GetInt32("student_id"),

                                StudentName =
                                    reader.GetString("student_name"),

                                PackageName =
                                    reader.GetString("package_name"),

                                EnrollmentStatus =
                                    reader.GetString("enrollment_status"),

                                RequiredTheoryLessons =
                                    reader.GetInt32("theory_lessons"),

                                RequiredPracticalLessons =
                                    reader.GetInt32("practical_lessons"),

                                CompletedTheoryLessons =
                                    reader.GetInt32("completed_theory"),

                                CompletedPracticalLessons =
                                    reader.GetInt32("completed_practical"),

                                ScheduledLessons =
                                    reader.GetInt32("scheduled_lessons"),

                                AbsentLessons =
                                    reader.GetInt32("absent_lessons"),

                                CancelledLessons =
                                    reader.GetInt32("cancelled_lessons")
                            };
                        }
                    }
                }
            }

            throw new InvalidOperationException(
                "Training progress is unavailable or access is denied.");
        }

        // Load lesson attendance and feedback history

        public List<Booking> GetLessonHistory(int enrollmentId)
        {
            if (enrollmentId <= 0)
            {
                throw new ArgumentException(
                    "Select a valid enrollment.");
            }

            List<Booking> bookings =
                new List<Booking>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string sql = @"
                    SELECT
                        b.booking_id,
                        b.enrollment_id,
                        b.instructor_id,
                        b.vehicle_id,
                        b.lesson_type,
                        b.booking_date,
                        b.start_time,
                        b.end_time,
                        b.status,
                        b.skill_rating,
                        b.feedback,
                        i.full_name AS instructor_name

                    FROM bookings b

                    INNER JOIN enrollments e
                        ON b.enrollment_id = e.enrollment_id

                    INNER JOIN instructors i
                        ON b.instructor_id = i.instructor_id

                    WHERE b.enrollment_id = @enrollmentId

                    AND
                    (
                        @role <> 'Instructor'
                        OR b.instructor_id = @instructorId
                    )

                    AND " + AccessCondition + @"

                    ORDER BY b.booking_date DESC,
                             b.start_time DESC";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    AddAccessParameters(command);

                    command.Parameters.AddWithValue(
                        "@enrollmentId", enrollmentId);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            bookings.Add(new Booking
                            {
                                BookingId =
                                    reader.GetInt32("booking_id"),

                                EnrollmentId =
                                    reader.GetInt32("enrollment_id"),

                                InstructorId =
                                    reader.GetInt32("instructor_id"),

                                VehicleId =
                                    reader["vehicle_id"] == DBNull.Value
                                    ? (int?)null
                                    : reader.GetInt32("vehicle_id"),

                                LessonType =
                                    reader.GetString("lesson_type"),

                                BookingDate =
                                    reader.GetDateTime("booking_date"),

                                StartTime =
                                    (TimeSpan)reader["start_time"],

                                EndTime =
                                    (TimeSpan)reader["end_time"],

                                Status =
                                    reader.GetString("status"),

                                InstructorName =
                                    reader.GetString("instructor_name"),

                                SkillRating =
                                    Convert.ToString(reader["skill_rating"]),

                                Feedback =
                                    Convert.ToString(reader["feedback"])
                            });
                        }
                    }
                }
            }

            return bookings;
        }
    }
}