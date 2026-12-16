using System;
using System.Collections.Generic;
using System.Data;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class TrainingProgressService
    {
        private readonly DatabaseConnection db = new DatabaseConnection();

        // Account access is checked against the live database, not only Session.
        private const string AccountCondition = @"
            EXISTS (SELECT 1 FROM users u
                WHERE u.user_id = @userId AND u.role = @role
                  AND u.status = 'Active'
                  AND (u.role IN ('Admin', 'Receptionist')
                    OR (u.role = 'Instructor'
                        AND u.instructor_id = @instructorId
                        AND EXISTS (SELECT 1 FROM instructors i
                            WHERE i.instructor_id = @instructorId
                              AND i.status = 'Active'))))";

        // Preserve the existing enrollment assignment rule.
        private const string AccessCondition = AccountCondition + @"
            AND (@role <> 'Instructor' OR EXISTS
                (SELECT 1 FROM bookings assigned
                 WHERE assigned.enrollment_id = e.enrollment_id
                   AND assigned.instructor_id = @instructorId
                   AND assigned.status IN ('Scheduled', 'Completed', 'Absent')))";

        public sealed class ProgressSnapshot
        {
            public TrainingProgress Progress { get; private set; }
            public List<Booking> History { get; private set; }

            internal ProgressSnapshot(TrainingProgress progress, List<Booking> history)
            {
                Progress = progress;
                History = history;
            }
        }

        private static User RequireSession()
        {
            User user = Session.CurrentUser;
            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Please log in first.");

            string role = user.GetRole();
            if (role == "Instructor")
            {
                InstructorUser instructor = user as InstructorUser;
                if (instructor == null || instructor.InstructorId <= 0)
                    throw new UnauthorizedAccessException("Invalid instructor account.");
            }
            else if (role != "Admin" && role != "Receptionist")
            {
                throw new UnauthorizedAccessException("Access denied.");
            }
            return user;
        }

        private static void VerifySession(User user)
        {
            if (!object.ReferenceEquals(Session.CurrentUser, user))
                throw new UnauthorizedAccessException("The session has changed.");
        }

        private static void AddAccessParameters(MySqlCommand command, User user)
        {
            VerifySession(user);
            InstructorUser instructor = user as InstructorUser;
            command.Parameters.AddWithValue("@userId", user.UserId);
            command.Parameters.AddWithValue("@role", user.GetRole());
            command.Parameters.AddWithValue("@instructorId",
                instructor == null ? 0 : instructor.InstructorId);
        }

        private static MySqlCommand CreateCommand(string sql,
            MySqlConnection connection, MySqlTransaction transaction, User user)
        {
            MySqlCommand command = new MySqlCommand(sql, connection);
            try
            {
                if (transaction != null)
                    command.Transaction = transaction;
                AddAccessParameters(command, user);
                return command;
            }
            catch
            {
                command.Dispose();
                throw;
            }
        }

        private static void EnsureAccess(MySqlConnection connection,
            MySqlTransaction transaction, User user, int? enrollmentId)
        {
            string sql = enrollmentId.HasValue
                ? "SELECT EXISTS (SELECT 1 FROM enrollments e WHERE e.enrollment_id = @enrollmentId AND "
                    + AccessCondition + ")"
                : "SELECT " + AccountCondition;

            using (var command = CreateCommand(sql, connection, transaction, user))
            {
                if (enrollmentId.HasValue)
                    command.Parameters.AddWithValue("@enrollmentId", enrollmentId.Value);

                if (Convert.ToInt32(command.ExecuteScalar()) != 1)
                    throw new UnauthorizedAccessException("You do not have access to this record.");
            }
        }

        private static void ValidateEnrollmentId(int enrollmentId)
        {
            if (enrollmentId <= 0)
                throw new ArgumentException("Select a valid enrollment.");
        }

        // Consistent InnoDB snapshot for authorization and all reads. Recheck
        // authorization after the transaction using a new autocommit read.
        private T ReadAuthorized<T>(int? enrollmentId,
            Func<MySqlConnection, MySqlTransaction, User, T> read)
        {
            User user = RequireSession();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                T result;
                using (var transaction = connection.BeginTransaction(IsolationLevel.RepeatableRead))
                {
                    try
                    {
                        EnsureAccess(connection, transaction, user, enrollmentId);
                        result = read(connection, transaction, user);
                        transaction.Commit();
                    }
                    catch
                    {
                        // A failed rollback must not replace the original exception.
                        try { transaction.Rollback(); } catch { }
                        throw;
                    }
                }
                EnsureAccess(connection, null, user, enrollmentId);
                VerifySession(user);
                return result;
            }
        }

        public List<Enrollment> GetEnrollments()
        {
            return ReadAuthorized<List<Enrollment>>(null, ReadEnrollments);
        }

        // Used when interacting with the page and while the page is visible.
        // Only IDs are returned; no additional sensitive records are cached.
        public HashSet<int> GetAccessibleEnrollmentIds()
        {
            User user = RequireSession();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccess(connection, null, user, null);
                string sql = "SELECT e.enrollment_id FROM enrollments e WHERE " + AccessCondition;
                var ids = new HashSet<int>();
                using (var command = CreateCommand(sql, connection, null, user))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        ids.Add(reader.GetInt32("enrollment_id"));
                }
                EnsureAccess(connection, null, user, null);
                VerifySession(user);
                return ids;
            }
        }

        private static List<Enrollment> ReadEnrollments(MySqlConnection connection,
            MySqlTransaction transaction, User user)
        {
            var enrollments = new List<Enrollment>();
            string sql = @"
                SELECT e.enrollment_id, e.student_id, e.package_id,
                       e.theory_lessons, e.practical_lessons, e.enrollment_date,
                       e.status, s.full_name AS student_name, p.package_name
                FROM enrollments e
                INNER JOIN students s ON e.student_id = s.student_id
                INNER JOIN packages p ON e.package_id = p.package_id
                WHERE " + AccessCondition + @"
                ORDER BY s.full_name, e.enrollment_id DESC";

            using (var command = CreateCommand(sql, connection, transaction, user))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    enrollments.Add(new Enrollment
                    {
                        EnrollmentId = reader.GetInt32("enrollment_id"),
                        StudentId = reader.GetInt32("student_id"),
                        PackageId = reader.GetInt32("package_id"),
                        StudentName = reader.GetString("student_name"),
                        PackageName = reader.GetString("package_name"),
                        TheoryLessons = reader.GetInt32("theory_lessons"),
                        PracticalLessons = reader.GetInt32("practical_lessons"),
                        EnrollmentDate = reader.GetDateTime("enrollment_date"),
                        Status = reader.GetString("status")
                    });
                }
            }
            return enrollments;
        }

        public TrainingProgress GetProgress(int enrollmentId)
        {
            ValidateEnrollmentId(enrollmentId);
            return ReadAuthorized<TrainingProgress>(enrollmentId,
                (connection, transaction, user) => ReadProgress(connection, transaction, user, enrollmentId));
        }

        public List<Booking> GetLessonHistory(int enrollmentId)
        {
            ValidateEnrollmentId(enrollmentId);
            // ReadAuthorized explicitly checks access to THIS enrollment.
            // An unauthorized or missing enrollment throws; an authorized
            // enrollment with no bookings returns an empty list.
            return ReadAuthorized<List<Booking>>(enrollmentId,
                (connection, transaction, user) => ReadLessonHistory(connection, transaction, user, enrollmentId));
        }

        public ProgressSnapshot GetSnapshot(int enrollmentId)
        {
            ValidateEnrollmentId(enrollmentId);
            return ReadAuthorized<ProgressSnapshot>(enrollmentId,
                (connection, transaction, user) => new ProgressSnapshot(
                    ReadProgress(connection, transaction, user, enrollmentId),
                    ReadLessonHistory(connection, transaction, user, enrollmentId)));
        }

        private static TrainingProgress ReadProgress(MySqlConnection connection,
            MySqlTransaction transaction, User user, int enrollmentId)
        {
            string sql = @"
                SELECT e.enrollment_id, e.student_id, s.full_name AS student_name,
                       p.package_name, e.status AS enrollment_status,
                       e.theory_lessons, e.practical_lessons,
                       COUNT(CASE WHEN b.lesson_type = 'Theory' AND b.status = 'Completed' THEN 1 END) AS completed_theory,
                       COUNT(CASE WHEN b.lesson_type = 'Practical' AND b.status = 'Completed' THEN 1 END) AS completed_practical,
                       COUNT(CASE WHEN b.status = 'Scheduled' THEN 1 END) AS scheduled_lessons,
                       COUNT(CASE WHEN b.status = 'Absent' THEN 1 END) AS absent_lessons,
                       COUNT(CASE WHEN b.status = 'Cancelled' THEN 1 END) AS cancelled_lessons
                FROM enrollments e
                INNER JOIN students s ON e.student_id = s.student_id
                INNER JOIN packages p ON e.package_id = p.package_id
                LEFT JOIN bookings b ON e.enrollment_id = b.enrollment_id
                WHERE e.enrollment_id = @enrollmentId AND " + AccessCondition + @"
                GROUP BY e.enrollment_id, e.student_id, s.full_name, p.package_name,
                         e.status, e.theory_lessons, e.practical_lessons";

            using (var command = CreateCommand(sql, connection, transaction, user))
            {
                command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
                using (var reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        return new TrainingProgress
                        {
                            EnrollmentId = reader.GetInt32("enrollment_id"),
                            StudentId = reader.GetInt32("student_id"),
                            StudentName = reader.GetString("student_name"),
                            PackageName = reader.GetString("package_name"),
                            EnrollmentStatus = reader.GetString("enrollment_status"),
                            RequiredTheoryLessons = reader.GetInt32("theory_lessons"),
                            RequiredPracticalLessons = reader.GetInt32("practical_lessons"),
                            CompletedTheoryLessons = reader.GetInt32("completed_theory"),
                            CompletedPracticalLessons = reader.GetInt32("completed_practical"),
                            ScheduledLessons = reader.GetInt32("scheduled_lessons"),
                            AbsentLessons = reader.GetInt32("absent_lessons"),
                            CancelledLessons = reader.GetInt32("cancelled_lessons")
                        };
                    }
                }
            }
            throw new UnauthorizedAccessException("Training progress is unavailable or access is denied.");
        }

        private static List<Booking> ReadLessonHistory(MySqlConnection connection,
            MySqlTransaction transaction, User user, int enrollmentId)
        {
            var bookings = new List<Booking>();
            string sql = @"
                SELECT b.booking_id, b.enrollment_id, b.instructor_id, b.vehicle_id,
                       b.lesson_type, b.booking_date, b.start_time, b.end_time,
                       b.status, b.skill_rating, b.feedback, i.full_name AS instructor_name
                FROM bookings b
                INNER JOIN enrollments e ON b.enrollment_id = e.enrollment_id
                INNER JOIN instructors i ON b.instructor_id = i.instructor_id
                WHERE b.enrollment_id = @enrollmentId
                  AND (@role <> 'Instructor' OR b.instructor_id = @instructorId)
                  AND " + AccessCondition + @"
                ORDER BY b.booking_date DESC, b.start_time DESC, b.booking_id DESC";

            using (var command = CreateCommand(sql, connection, transaction, user))
            {
                command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        bookings.Add(new Booking
                        {
                            BookingId = reader.GetInt32("booking_id"),
                            EnrollmentId = reader.GetInt32("enrollment_id"),
                            InstructorId = reader.GetInt32("instructor_id"),
                            VehicleId = reader["vehicle_id"] == DBNull.Value
                                ? (int?)null : reader.GetInt32("vehicle_id"),
                            LessonType = reader.GetString("lesson_type"),
                            BookingDate = reader.GetDateTime("booking_date"),
                            StartTime = (TimeSpan)reader["start_time"],
                            EndTime = (TimeSpan)reader["end_time"],
                            Status = reader.GetString("status"),
                            InstructorName = reader.GetString("instructor_name"),
                            SkillRating = Convert.ToString(reader["skill_rating"]),
                            Feedback = Convert.ToString(reader["feedback"])
                        });
                    }
                }
            }
            return bookings;
        }
    }
}
