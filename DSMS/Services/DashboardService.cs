using System;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;
using System.Collections.Generic;
using System.Data;

namespace DSMS.Services
{
    public class DashboardService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        private static DateTime GetSchoolDateTime(
            MySqlConnection connection)
        {
            using (var command = new MySqlCommand(
                @"SELECT DATE_ADD(
            UTC_TIMESTAMP(6),
            INTERVAL 330 MINUTE)",
                connection))
            {
                return DateTime.SpecifyKind(
                    Convert.ToDateTime(
                        command.ExecuteScalar()),
                    DateTimeKind.Unspecified);
            }
        }

        public DashboardData GetStudentStatistics()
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
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_students,
                        COUNT(CASE WHEN status = 'Active'
                            THEN 1 END) AS active_students,
                        COUNT(CASE WHEN status = 'Inactive'
                            THEN 1 END) AS inactive_students
                    FROM students";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalStudents =
                                reader.GetInt32("total_students");

                            data.ActiveStudents =
                                reader.GetInt32("active_students");

                            data.InactiveStudents =
                                reader.GetInt32("inactive_students");
                        }
                    }
                }
            }

            return data;
        }

        // Get Instructor Statistics

        public DashboardData GetInstructorStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            if (Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_instructors,

                        COUNT(CASE
                            WHEN status = 'Active'
                            THEN 1 END)
                            AS active_instructors,

                        COUNT(CASE
                            WHEN status = 'Inactive'
                            THEN 1 END)
                            AS inactive_instructors

                    FROM instructors";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalInstructors =
                                reader.GetInt32(
                                    "total_instructors");

                            data.ActiveInstructors =
                                reader.GetInt32(
                                    "active_instructors");

                            data.InactiveInstructors =
                                reader.GetInt32(
                                    "inactive_instructors");
                        }
                    }
                }
            }

            return data;
        }

        // Get Vehicle Statistics

        public DashboardData GetVehicleStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            if (Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_vehicles,

                        COUNT(CASE
                            WHEN status = 'Available'
                            THEN 1 END)
                            AS available_vehicles,

                        COUNT(CASE
                            WHEN status = 'Maintenance'
                            THEN 1 END)
                            AS maintenance_vehicles,

                        COUNT(CASE
                            WHEN status = 'Inactive'
                            THEN 1 END)
                            AS inactive_vehicles

                    FROM vehicles";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalVehicles =
                                reader.GetInt32(
                                    "total_vehicles");

                            data.AvailableVehicles =
                                reader.GetInt32(
                                    "available_vehicles");

                            data.MaintenanceVehicles =
                                reader.GetInt32(
                                    "maintenance_vehicles");

                            data.InactiveVehicles =
                                reader.GetInt32(
                                    "inactive_vehicles");
                        }
                    }
                }
            }

            return data;
        }

        // Get Today's Lesson Statistics and Schedule

        public DashboardData GetTodayLessonStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role =
                Session.CurrentUser.GetRole();

            if (role != "Admin" &&
                role != "Receptionist")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                DateTime today =
                    GetSchoolDateTime(connection).Date;

                string query = @"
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

                        s.full_name AS student_name,

                        i.full_name AS instructor_name,

                        v.registration_number

                    FROM bookings b

                    INNER JOIN enrollments e
                        ON b.enrollment_id =
                           e.enrollment_id

                    INNER JOIN students s
                        ON e.student_id =
                           s.student_id

                    INNER JOIN instructors i
                        ON b.instructor_id =
                           i.instructor_id

                    LEFT JOIN vehicles v
                        ON b.vehicle_id =
                           v.vehicle_id

                    WHERE b.booking_date = @today

                    ORDER BY
                        b.start_time,
                        b.booking_id";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@today", today);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            Booking booking = new Booking
                            {
                                BookingId =
                                    reader.GetInt32(
                                        "booking_id"),

                                EnrollmentId =
                                    reader.GetInt32(
                                        "enrollment_id"),

                                InstructorId =
                                    reader.GetInt32(
                                        "instructor_id"),

                                VehicleId =
                                    reader["vehicle_id"]
                                        == DBNull.Value
                                    ? (int?)null
                                    : reader.GetInt32(
                                        "vehicle_id"),

                                StudentName =
                                    reader.GetString(
                                        "student_name"),

                                InstructorName =
                                    reader.GetString(
                                        "instructor_name"),

                                RegistrationNumber =
                                    reader["registration_number"]
                                        == DBNull.Value
                                    ? null
                                    : reader.GetString(
                                        "registration_number"),

                                LessonType =
                                    reader.GetString(
                                        "lesson_type"),

                                BookingDate =
                                    reader.GetDateTime(
                                        "booking_date"),

                                StartTime =
                                    (TimeSpan)
                                    reader["start_time"],

                                EndTime =
                                    (TimeSpan)
                                    reader["end_time"],

                                Status =
                                    reader.GetString(
                                        "status")
                            };

                            data.TodaySchedule.Add(booking);

                            switch (booking.Status)
                            {
                                case "Scheduled":
                                    data.ScheduledLessons++;
                                    break;

                                case "Completed":
                                    data.CompletedLessons++;
                                    break;

                                case "Cancelled":
                                    data.CancelledLessons++;
                                    break;

                                case "Absent":
                                    data.AbsentLessons++;
                                    break;
                            }
                        }
                    }
                }
            }

            data.TodayLessons =
                data.ScheduledLessons +
                data.CompletedLessons +
                data.AbsentLessons;

            return data;
        }

        // Get Payment Statistics

        public DashboardData GetPaymentStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role =
                Session.CurrentUser.GetRole();

            if (role != "Admin" &&
                role != "Receptionist")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            DateTime today = DateTime.Today;

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT

                        COUNT(CASE
                            WHEN balances.outstanding > 0
                            THEN 1 END)
                            AS pending_payments,

                        COUNT(CASE
                            WHEN balances.outstanding = 0
                            THEN 1 END)
                            AS fully_paid,

                        COALESCE(
                            SUM(balances.outstanding), 0)
                            AS outstanding_amount,

                        (
                            SELECT COALESCE(SUM(amount), 0)
                            FROM payments
                            WHERE payment_date = @today
                        ) AS today_collections

                    FROM
                    (
                        SELECT
                            e.enrollment_id,

                            GREATEST(
                                e.final_fee -
                                COALESCE(p.total_paid, 0),
                                0
                            ) AS outstanding

                        FROM enrollments e

                        LEFT JOIN
                        (
                            SELECT
                                enrollment_id,
                                SUM(amount) AS total_paid

                            FROM payments

                            GROUP BY enrollment_id

                        ) p
                            ON e.enrollment_id =
                               p.enrollment_id

                        WHERE e.status = 'Active'

                    ) balances";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@today", today);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.PendingPayments =
                                reader.GetInt32(
                                    "pending_payments");

                            data.FullyPaidEnrollments =
                                reader.GetInt32(
                                    "fully_paid");

                            data.OutstandingAmount =
                                reader.GetDecimal(
                                    "outstanding_amount");

                            data.TodayCollections =
                                reader.GetDecimal(
                                    "today_collections");
                        }
                    }
                }
            }

            return data;
        }

        // Get Instructor Dashboard Statistics

        public DashboardData GetMyInstructorStatistics()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                data.SchoolDateTime =
                    GetSchoolDateTime(connection);

                DateTime today =
                    data.SchoolDateTime.Date;

                using (var transaction =
                    connection.BeginTransaction(
                        IsolationLevel.RepeatableRead))
                {
                    // Validate active instructor account

                    string accessSql = @"
                        SELECT COUNT(*)
                        FROM users u

                        INNER JOIN instructors i
                            ON u.instructor_id =
                               i.instructor_id

                        WHERE u.user_id = @userId
                          AND u.instructor_id = @instructorId
                          AND u.role = 'Instructor'
                          AND u.status = 'Active'
                          AND i.status = 'Active'";

                    using (var command =
                        new MySqlCommand(
                            accessSql,
                            connection,
                            transaction))
                    {
                        command.Parameters.AddWithValue(
                            "@userId", instructor.UserId);

                        command.Parameters.AddWithValue(
                            "@instructorId",
                            instructor.InstructorId);

                        if (Convert.ToInt32(
                            command.ExecuteScalar()) != 1)
                        {
                            throw new UnauthorizedAccessException(
                                "Inactive or invalid instructor account.");
                        }
                    }

                    // Instructor summary statistics

                    string statisticsSql = @"
                        SELECT

                            COUNT(DISTINCT CASE
                                WHEN e.status = 'Active'
                                 AND s.status = 'Active'
                                 AND b.status IN
                                    ('Scheduled',
                                     'Completed',
                                     'Absent')
                                THEN e.student_id
                            END) AS my_students,

                            COUNT(CASE
                                WHEN b.status = 'Completed'
                                THEN 1 END)
                                AS my_completed_lessons

                        FROM bookings b

                        INNER JOIN enrollments e
                            ON b.enrollment_id =
                               e.enrollment_id

                        INNER JOIN students s
                            ON e.student_id = s.student_id

                        WHERE b.instructor_id =
                              @instructorId";

                    using (var command =
                        new MySqlCommand(
                            statisticsSql,
                            connection,
                            transaction))
                    {
                        command.Parameters.AddWithValue(
                            "@instructorId",
                            instructor.InstructorId);

                        using (var reader =
                            command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                data.MyStudents =
                                    reader.GetInt32(
                                        "my_students");

                                data.MyCompletedLessons =
                                    reader.GetInt32(
                                        "my_completed_lessons");
                            }
                        }
                    }

                    // Instructor's Today's Schedule

                    string scheduleSql = @"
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

                            s.full_name AS student_name,

                            i.full_name AS instructor_name,

                            v.registration_number

                        FROM bookings b

                        INNER JOIN enrollments e
                            ON b.enrollment_id =
                               e.enrollment_id

                        INNER JOIN students s
                            ON e.student_id =
                               s.student_id

                        INNER JOIN instructors i
                            ON b.instructor_id =
                               i.instructor_id

                        LEFT JOIN vehicles v
                            ON b.vehicle_id =
                               v.vehicle_id

                        WHERE b.instructor_id =
                              @instructorId

                          AND b.booking_date = @today

                        ORDER BY
                            b.start_time,
                            b.booking_id";

                    using (var command =
                        new MySqlCommand(
                            scheduleSql,
                            connection,
                            transaction))
                    {
                        command.Parameters.AddWithValue(
                            "@instructorId",
                            instructor.InstructorId);

                        command.Parameters.AddWithValue(
                            "@today", today);

                        using (var reader =
                            command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                Booking booking = new Booking
                                {
                                    BookingId =
                                        reader.GetInt32(
                                            "booking_id"),

                                    EnrollmentId =
                                        reader.GetInt32(
                                            "enrollment_id"),

                                    InstructorId =
                                        reader.GetInt32(
                                            "instructor_id"),

                                    VehicleId =
                                        reader["vehicle_id"]
                                            == DBNull.Value
                                        ? (int?)null
                                        : reader.GetInt32(
                                            "vehicle_id"),

                                    StudentName =
                                        reader.GetString(
                                            "student_name"),

                                    InstructorName =
                                        reader.GetString(
                                            "instructor_name"),

                                    RegistrationNumber =
                                        reader["registration_number"]
                                            == DBNull.Value
                                        ? null
                                        : reader.GetString(
                                            "registration_number"),

                                    LessonType =
                                        reader.GetString(
                                            "lesson_type"),

                                    BookingDate =
                                        reader.GetDateTime(
                                            "booking_date"),

                                    StartTime =
                                        (TimeSpan)
                                        reader["start_time"],

                                    EndTime =
                                        (TimeSpan)
                                        reader["end_time"],

                                    Status =
                                        reader.GetString(
                                            "status")
                                };

                                data.TodaySchedule.Add(booking);

                                switch (booking.Status)
                                {
                                    case "Scheduled":
                                        data.ScheduledLessons++;
                                        break;

                                    case "Completed":
                                        data.CompletedLessons++;
                                        break;

                                    case "Absent":
                                        data.AbsentLessons++;
                                        break;

                                    case "Cancelled":
                                        data.CancelledLessons++;
                                        break;
                                }
                            }
                        }
                    }

                    data.TodayLessons =
                        data.ScheduledLessons +
                        data.CompletedLessons +
                        data.AbsentLessons;

                    transaction.Commit();
                }

                // Recheck account access after the snapshot.

                const string recheckSql = @"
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
                    new MySqlCommand(recheckSql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId", instructor.UserId);

                    command.Parameters.AddWithValue(
                        "@instructorId", instructor.InstructorId);

                    if (Convert.ToInt32(command.ExecuteScalar()) != 1 ||
                        !object.ReferenceEquals(
                            Session.CurrentUser, instructor))
                    {
                        throw new UnauthorizedAccessException(
                            "Instructor access has changed.");
                    }
                }
            }

            return data;
        }

        // Examination Dashboard Statistics

        public DashboardData GetExaminationStatistics()
        {
            User user = Session.CurrentUser;

            if (user == null || user.UserId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            string role = user.GetRole();

            InstructorUser instructor =
                user as InstructorUser;

            if (role != "Receptionist" &&
                role != "Instructor")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            if (role == "Instructor" &&
                (instructor == null ||
                 instructor.InstructorId <= 0))
            {
                throw new UnauthorizedAccessException(
                    "Invalid instructor account.");
            }

            int instructorId =
                instructor == null
                    ? 0
                    : instructor.InstructorId;

            DashboardData data =
                new DashboardData();

            const string accessCondition = @"
                EXISTS (
                    SELECT 1
                    FROM users u
                    WHERE u.user_id = @userId
                      AND u.role = @role
                      AND u.status = 'Active'
                      AND (
                          u.role = 'Receptionist'
                          OR (
                              u.role = 'Instructor'
                              AND u.instructor_id = @instructorId
                              AND EXISTS (      
                                  SELECT 1
                                  FROM instructors i
                                  WHERE i.instructor_id = @instructorId
                                    AND i.status = 'Active'
                              )
                          )
                      )
                )";

            using (var connection = db.GetConnection())
            {
                connection.Open();

                DateTime now = GetSchoolDateTime(connection);

                using (var command =
                    new MySqlCommand(
                        "SELECT " + accessCondition,
                        connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId", user.UserId);

                    command.Parameters.AddWithValue(
                        "@role", role);

                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

                    if (Convert.ToInt32(
                        command.ExecuteScalar()) != 1)
                    {
                        throw new UnauthorizedAccessException(
                            "Account access denied.");
                    }
                }

                string sql = @"
                    SELECT
                        COUNT(*) AS upcoming_exams,

                        COUNT(CASE
                            WHEN x.exam_type = 'Theory'
                            THEN 1 END)
                            AS upcoming_theory,

                        COUNT(CASE
                            WHEN x.exam_type = 'Practical'
                            THEN 1 END)
                            AS upcoming_practical,

                        COUNT(CASE
                            WHEN x.exam_date = @today
                            THEN 1 END)
                            AS today_exams

                    FROM examinations x

                    INNER JOIN enrollments e
                        ON x.enrollment_id =
                           e.enrollment_id

                    WHERE x.status = 'Scheduled'

                      AND (
                          x.exam_date > @today
                          OR (
                              x.exam_date = @today
                              AND x.exam_time > @nowTime
                          )
                      )

                      AND " + accessCondition + @"

                      AND (
                          @role = 'Receptionist'

                          OR EXISTS (
                              SELECT 1
                              FROM bookings b

                              WHERE b.enrollment_id =
                                    e.enrollment_id

                                AND b.instructor_id =
                                    @instructorId

                                AND b.status IN (
                                    'Scheduled',
                                    'Completed',
                                    'Absent'
                                )
                          )
                      )";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId", user.UserId);

                    command.Parameters.AddWithValue(
                        "@role", role);

                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

                    command.Parameters.AddWithValue(
                        "@today", now.Date);

                    command.Parameters.AddWithValue(
                        "@nowTime", now.TimeOfDay);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.UpcomingExams =
                                reader.GetInt32(
                                    "upcoming_exams");

                            data.UpcomingTheoryExams =
                                reader.GetInt32(
                                    "upcoming_theory");

                            data.UpcomingPracticalExams =
                                reader.GetInt32(
                                    "upcoming_practical");

                            data.TodayExams =
                                reader.GetInt32(
                                    "today_exams");
                        }
                    }
                }

                // Revalidate account access.

                using (var command =
                    new MySqlCommand(
                        "SELECT " + accessCondition,
                        connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId", user.UserId);

                    command.Parameters.AddWithValue(
                        "@role", role);

                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

                    if (Convert.ToInt32(
                        command.ExecuteScalar()) != 1 ||
                        !object.ReferenceEquals(
                            Session.CurrentUser, user))
                    {
                        throw new UnauthorizedAccessException(
                            "Account access has changed.");
                    }
                }
            }

            return data;
        }

        public DashboardData GetEnrollmentChartData()
        {
            User user = Session.CurrentUser;

            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Access denied.");

            string role = user.GetRole();

            if (role != "Admin" && role != "Receptionist")
                throw new UnauthorizedAccessException("Access denied.");

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                // Verify that the current account is still active.
                string accessSql = @"
            SELECT COUNT(*)
            FROM users
            WHERE user_id = @userId
              AND role = @role
              AND status = 'Active';";

                using (var accessCommand = new MySqlCommand(accessSql, connection))
                {
                    accessCommand.Parameters.AddWithValue("@userId", user.UserId);
                    accessCommand.Parameters.AddWithValue("@role", role);

                    if (Convert.ToInt32(accessCommand.ExecuteScalar()) != 1)
                        throw new UnauthorizedAccessException("Account access denied.");
                }

                string sql = @"
            SELECT status, COUNT(*) AS total
            FROM students
            GROUP BY status;";

                using (var command = new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        data.EnrollmentChartData.Add(new DashboardChartPoint
                        {
                            Label = reader["status"].ToString(),
                            Value = Convert.ToInt32(reader["total"])
                        });
                    }
                }
            }

            if (!ReferenceEquals(Session.CurrentUser, user))
                throw new UnauthorizedAccessException("Session changed. Please log in again.");

            return data;
        }

        public DashboardData GetTrainingProgressChartData()
        {
            User user = Session.CurrentUser;

            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Access denied.");

            string role = user.GetRole();

            if (role != "Admin" && role != "Receptionist")
                throw new UnauthorizedAccessException("Access denied.");

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string accessSql = @"
            SELECT COUNT(*)
            FROM users
            WHERE user_id = @userId
              AND role = @role
              AND status = 'Active';";

                using (var accessCommand = new MySqlCommand(accessSql, connection))
                {
                    accessCommand.Parameters.AddWithValue("@userId", user.UserId);
                    accessCommand.Parameters.AddWithValue("@role", role);

                    if (Convert.ToInt32(accessCommand.ExecuteScalar()) != 1)
                        throw new UnauthorizedAccessException("Account access denied.");
                }

                string sql = @"
            SELECT
                (
                    SELECT COALESCE(SUM(e.theory_lessons), 0)
                    FROM enrollments e
                    WHERE e.status = 'Active'
                ) AS required_theory,

                (
                    SELECT COALESCE(SUM(e.practical_lessons), 0)
                    FROM enrollments e
                    WHERE e.status = 'Active'
                ) AS required_practical,

                (
                    SELECT COUNT(*)
                    FROM bookings b
                    INNER JOIN enrollments e
                        ON e.enrollment_id = b.enrollment_id
                    WHERE e.status = 'Active'
                      AND b.lesson_type = 'Theory'
                      AND b.status = 'Completed'
                ) AS completed_theory,

                (
                    SELECT COUNT(*)
                    FROM bookings b
                    INNER JOIN enrollments e
                        ON e.enrollment_id = b.enrollment_id
                    WHERE e.status = 'Active'
                      AND b.lesson_type = 'Practical'
                      AND b.status = 'Completed'
                ) AS completed_practical;";

                using (var command = new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        int requiredTheory =
                            Convert.ToInt32(reader["required_theory"]);

                        int requiredPractical =
                            Convert.ToInt32(reader["required_practical"]);

                        int completedTheory =
                            Convert.ToInt32(reader["completed_theory"]);

                        int completedPractical =
                            Convert.ToInt32(reader["completed_practical"]);

                        data.TrainingProgressChartData.Add(
                            new DashboardChartPoint
                            {
                                Label = "Completed Theory",
                                Value = completedTheory
                            });

                        data.TrainingProgressChartData.Add(
                            new DashboardChartPoint
                            {
                                Label = "Remaining Theory",
                                Value = Math.Max(0, requiredTheory - completedTheory)
                            });

                        data.TrainingProgressChartData.Add(
                            new DashboardChartPoint
                            {
                                Label = "Completed Practical",
                                Value = completedPractical
                            });

                        data.TrainingProgressChartData.Add(
                            new DashboardChartPoint
                            {
                                Label = "Remaining Practical",
                                Value = Math.Max(0, requiredPractical - completedPractical)
                            });
                    }
                }
            }

            if (!ReferenceEquals(Session.CurrentUser, user))
                throw new UnauthorizedAccessException(
                    "Session changed. Please log in again.");

            return data;
        }

        public DashboardData GetPaymentChartData()
        {
            User user = Session.CurrentUser;

            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Access denied.");

            string role = user.GetRole();

            if (role != "Admin" && role != "Receptionist")
                throw new UnauthorizedAccessException("Access denied.");

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string accessSql = @"
            SELECT COUNT(*)
            FROM users
            WHERE user_id = @userId
              AND role = @role
              AND status = 'Active';";

                using (var accessCommand = new MySqlCommand(accessSql, connection))
                {
                    accessCommand.Parameters.AddWithValue("@userId", user.UserId);
                    accessCommand.Parameters.AddWithValue("@role", role);

                    if (Convert.ToInt32(accessCommand.ExecuteScalar()) != 1)
                        throw new UnauthorizedAccessException("Account access denied.");
                }

                string sql = @"
            SELECT
                COUNT(CASE
                    WHEN balance <= 0 THEN 1
                END) AS fully_paid,
                COUNT(CASE
                    WHEN balance > 0 THEN 1
                END) AS pending
            FROM
            (
                SELECT
                    e.enrollment_id,
                    GREATEST(
                        e.final_fee - COALESCE(SUM(p.amount), 0),
                        0
                    ) AS balance
                FROM enrollments e
                LEFT JOIN payments p
                    ON p.enrollment_id = e.enrollment_id
                WHERE e.status = 'Active'
                GROUP BY e.enrollment_id, e.final_fee
            ) AS payment_summary;";

                using (var command = new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        data.PaymentChartData.Add(new DashboardChartPoint
                        {
                            Label = "Fully Paid",
                            Value = Convert.ToInt32(reader["fully_paid"])
                        });

                        data.PaymentChartData.Add(new DashboardChartPoint
                        {
                            Label = "Pending",
                            Value = Convert.ToInt32(reader["pending"])
                        });
                    }
                }
            }

            if (!ReferenceEquals(Session.CurrentUser, user))
                throw new UnauthorizedAccessException(
                    "Session changed. Please log in again.");

            return data;
        }

        public DashboardData GetMonthlyRegistrationChartData()
        {
            User user = Session.CurrentUser;

            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Access denied.");

            string role = user.GetRole();

            if (role != "Admin" && role != "Receptionist")
                throw new UnauthorizedAccessException("Access denied.");

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string accessSql = @"
            SELECT COUNT(*)
            FROM users
            WHERE user_id = @userId
              AND role = @role
              AND status = 'Active';";

                using (var accessCommand = new MySqlCommand(accessSql, connection))
                {
                    accessCommand.Parameters.AddWithValue("@userId", user.UserId);
                    accessCommand.Parameters.AddWithValue("@role", role);

                    if (Convert.ToInt32(accessCommand.ExecuteScalar()) != 1)
                        throw new UnauthorizedAccessException("Account access denied.");
                }

                DateTime schoolDate = GetSchoolDateTime(connection);
                DateTime firstMonth = new DateTime(
                    schoolDate.Year, schoolDate.Month, 1).AddMonths(-5);

                string sql = @"
            SELECT
                DATE_FORMAT(registration_date, '%Y-%m') AS month_key,
                COUNT(*) AS registrations
            FROM students
            WHERE registration_date >= @startDate
              AND registration_date < @endDate
            GROUP BY DATE_FORMAT(registration_date, '%Y-%m')
            ORDER BY month_key;";

                using (var command = new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@startDate", firstMonth.Date);

                    command.Parameters.AddWithValue(
                        "@endDate", schoolDate.Date.AddDays(1));

                    using (var reader = command.ExecuteReader())
                    {
                        var monthlyCounts =
                            new Dictionary<string, int>();

                        while (reader.Read())
                        {
                            monthlyCounts[reader["month_key"].ToString()] =
                                Convert.ToInt32(reader["registrations"]);
                        }

                        for (int i = 0; i < 6; i++)
                        {
                            DateTime month = firstMonth.AddMonths(i);
                            string key = month.ToString("yyyy-MM");

                            data.MonthlyRegistrationChartData.Add(
                                new MonthlyRegistrationData
                                {
                                    Month = month.ToString("MMM yyyy"),
                                    Registrations = monthlyCounts.ContainsKey(key)
                                        ? monthlyCounts[key]
                                        : 0
                                });
                        }
                    }
                }
            }

            if (!ReferenceEquals(Session.CurrentUser, user))
                throw new UnauthorizedAccessException(
                    "Session changed. Please log in again.");

            return data;
        }

    }
}
