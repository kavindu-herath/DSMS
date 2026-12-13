using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class BookingService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();


        // Check Booking Management Permission

        private void EnsurePermission()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role = Session.CurrentUser.GetRole();

            if (role != "Admin" &&
                role != "Receptionist")
            {
                throw new UnauthorizedAccessException(
                    "You do not have permission to manage bookings.");
            }
        }

        public List<Enrollment> GetActiveEnrollments()
        {
            EnsurePermission();

            List<Enrollment> enrollments =
                new List<Enrollment>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
            SELECT
                e.enrollment_id,
                e.student_id,
                e.package_id,
                e.course_fee,
                e.discount_percent,
                e.final_fee,
                e.theory_lessons,
                e.practical_lessons,
                e.vehicle_category,
                e.transmission,
                e.enrollment_date,
                e.status,
                s.full_name AS student_name,
                s.nic AS student_nic,
                p.package_name
            FROM enrollments e
            INNER JOIN students s
                ON e.student_id = s.student_id
            INNER JOIN packages p
                ON e.package_id = p.package_id
            WHERE e.status = 'Active'
                AND s.status = 'Active'
            ORDER BY s.full_name, e.enrollment_id";

                using (var command =
                    new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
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

                            StudentNIC =
                                reader.GetString("student_nic"),

                            PackageName =
                                reader.GetString("package_name"),

                            CourseFee =
                                reader.GetDecimal("course_fee"),

                            DiscountPercent =
                                reader.GetDecimal("discount_percent"),

                            FinalFee =
                                reader.GetDecimal("final_fee"),

                            TheoryLessons =
                                reader.GetInt32("theory_lessons"),

                            PracticalLessons =
                                reader.GetInt32("practical_lessons"),

                            VehicleCategory =
                                reader.GetString("vehicle_category"),

                            Transmission =
                                reader.GetString("transmission"),

                            EnrollmentDate =
                                reader.GetDateTime("enrollment_date"),

                            Status =
                                reader.GetString("status")
                        });
                    }
                }
            }

            return enrollments;
        }

        public int GetRemainingLessons(
    int enrollmentId,
    string lessonType)
        {
            EnsurePermission();

            if (lessonType != "Theory" &&
                lessonType != "Practical")
            {
                throw new ArgumentException(
                    "Invalid lesson type.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
            SELECT
                CASE
                    WHEN @lessonType = 'Theory'
                    THEN e.theory_lessons
                    ELSE e.practical_lessons
                END -
                (
                    SELECT COUNT(*)
                    FROM bookings b
                    WHERE b.enrollment_id =
                        e.enrollment_id
                    AND b.lesson_type = @lessonType
                    AND b.status IN
                        ('Scheduled', 'Completed')
                )
            FROM enrollments e
            INNER JOIN students s
                ON e.student_id = s.student_id
            WHERE e.enrollment_id = @enrollmentId
                AND e.status = 'Active'
                AND s.status = 'Active'";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@enrollmentId", enrollmentId);

                    command.Parameters.AddWithValue(
                        "@lessonType", lessonType);

                    object result = command.ExecuteScalar();

                    if (result == null ||
                        result == DBNull.Value)
                    {
                        throw new InvalidOperationException(
                            "The enrollment is no longer active.");
                    }

                    return Math.Max(
                        0, Convert.ToInt32(result));
                }
            }
        }

        public bool HasInstructorConflict(
    int instructorId,
    DateTime bookingDate,
    TimeSpan startTime,
    TimeSpan endTime)
        {
            EnsurePermission();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
            SELECT COUNT(*)
            FROM bookings
            WHERE instructor_id = @instructorId
                AND booking_date = @bookingDate
                AND status IN ('Scheduled', 'Completed')
                AND start_time < @endTime
                AND end_time > @startTime";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

                    command.Parameters.Add(
                        "@bookingDate",
                        MySqlDbType.Date).Value = bookingDate.Date;

                    command.Parameters.Add(
                        "@startTime",
                        MySqlDbType.Time).Value = startTime;

                    command.Parameters.Add(
                        "@endTime",
                        MySqlDbType.Time).Value = endTime;

                    return Convert.ToInt64(
                        command.ExecuteScalar()) > 0;
                }
            }
        }


        public bool HasVehicleConflict(
    int vehicleId,
    DateTime bookingDate,
    TimeSpan startTime,
    TimeSpan endTime)
        {
            EnsurePermission();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
            SELECT COUNT(*)
            FROM bookings
            WHERE vehicle_id = @vehicleId
                AND booking_date = @bookingDate
                AND status IN ('Scheduled', 'Completed')
                AND start_time < @endTime
                AND end_time > @startTime";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@vehicleId", vehicleId);

                    command.Parameters.Add(
                        "@bookingDate",
                        MySqlDbType.Date).Value = bookingDate.Date;

                    command.Parameters.Add(
                        "@startTime",
                        MySqlDbType.Time).Value = startTime;

                    command.Parameters.Add(
                        "@endTime",
                        MySqlDbType.Time).Value = endTime;

                    return Convert.ToInt64(
                        command.ExecuteScalar()) > 0;
                }
            }
        }

        public bool HasStudentConflict(
    int studentId,
    DateTime bookingDate,
    TimeSpan startTime,
    TimeSpan endTime)
        {
            EnsurePermission();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
            SELECT COUNT(*)
            FROM bookings b
            INNER JOIN enrollments e
                ON b.enrollment_id = e.enrollment_id
            WHERE e.student_id = @studentId
                AND b.booking_date = @bookingDate
                AND b.status IN ('Scheduled', 'Completed')
                AND b.start_time < @endTime
                AND b.end_time > @startTime";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@studentId", studentId);

                    command.Parameters.Add(
                        "@bookingDate",
                        MySqlDbType.Date).Value = bookingDate.Date;

                    command.Parameters.Add(
                        "@startTime",
                        MySqlDbType.Time).Value = startTime;

                    command.Parameters.Add(
                        "@endTime",
                        MySqlDbType.Time).Value = endTime;

                    return Convert.ToInt64(
                        command.ExecuteScalar()) > 0;
                }
            }
        }


        public List<Booking> GetAllBookings()
        {
            EnsurePermission();

            List<Booking> bookings =
                new List<Booking>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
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
                b.created_at,
                s.full_name AS student_name,
                i.full_name AS instructor_name,
                v.registration_number

            FROM bookings b

            INNER JOIN enrollments e
                ON b.enrollment_id = e.enrollment_id

            INNER JOIN students s
                ON e.student_id = s.student_id

            INNER JOIN instructors i
                ON b.instructor_id = i.instructor_id

            LEFT JOIN vehicles v
                ON b.vehicle_id = v.vehicle_id

            ORDER BY
                b.booking_date DESC,
                b.start_time DESC,
                b.booking_id DESC";

                using (var command =
                    new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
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

                            SkillRating =
                                reader["skill_rating"] == DBNull.Value
                                ? null
                                : reader.GetString("skill_rating"),

                            Feedback =
                                reader["feedback"] == DBNull.Value
                                ? null
                                : reader.GetString("feedback"),

                            CreatedAt =
                                reader["created_at"] == DBNull.Value
                                ? (DateTime?)null
                                : reader.GetDateTime("created_at"),

                            StudentName =
                                reader.GetString("student_name"),

                            InstructorName =
                                reader.GetString("instructor_name"),

                            RegistrationNumber =
                                reader["registration_number"] == DBNull.Value
                                ? null
                                : reader.GetString("registration_number")
                        });
                    }
                }
            }

            return bookings;
        }



    }
    
}