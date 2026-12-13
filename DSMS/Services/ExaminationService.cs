using System;
using System.Collections.Generic;
using System.Data;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class ExaminationService
    {
        private readonly DatabaseConnection db = new DatabaseConnection();

        private const string AccountCondition = @"
            EXISTS (SELECT 1 FROM users u
                WHERE u.user_id = @userId AND u.role = @role
                  AND u.status = 'Active'
                  AND (u.role IN ('Admin', 'Receptionist')
                    OR (u.role = 'Instructor' AND u.instructor_id = @instructorId
                        AND EXISTS (SELECT 1 FROM instructors i
                            WHERE i.instructor_id = @instructorId
                              AND i.status = 'Active'))))";

        // Same enrollment assignment rule as Training Progress.
        private const string EnrollmentAccess = AccountCondition + @"
            AND (@role <> 'Instructor' OR EXISTS
                (SELECT 1 FROM bookings b
                 WHERE b.enrollment_id = e.enrollment_id
                   AND b.instructor_id = @instructorId
                   AND b.status IN ('Scheduled', 'Completed', 'Absent')))";

        private static User RequireSession(bool manage)
        {
            User user = Session.CurrentUser;
            if (user == null || user.UserId <= 0)
                throw new UnauthorizedAccessException("Please log in first.");
            string role = user.GetRole();
            if (role == "Admin" || role == "Receptionist")
                return user;
            InstructorUser instructor = user as InstructorUser;
            if (!manage && role == "Instructor" && instructor != null && instructor.InstructorId > 0)
                return user;
            throw new UnauthorizedAccessException("Access denied.");
        }

        private static void VerifySession(User user)
        {
            if (!object.ReferenceEquals(user, Session.CurrentUser))
                throw new UnauthorizedAccessException("The session has changed.");
        }

        private static MySqlCommand CreateCommand(string sql, MySqlConnection connection, User user)
        {
            VerifySession(user);
            var command = new MySqlCommand(sql, connection);
            try
            {
                InstructorUser instructor = user as InstructorUser;
                command.Parameters.AddWithValue("@userId", user.UserId);
                command.Parameters.AddWithValue("@role", user.GetRole());
                command.Parameters.AddWithValue("@instructorId", instructor == null ? 0 : instructor.InstructorId);
                return command;
            }
            catch
            {
                command.Dispose();
                throw;
            }
        }

        private static void EnsureAccount(MySqlConnection connection, User user)
        {
            using (var command = CreateCommand("SELECT " + AccountCondition, connection, user))
            {
                if (Convert.ToInt32(command.ExecuteScalar()) != 1)
                    throw new UnauthorizedAccessException("Account access is unavailable.");
            }
            VerifySession(user);
        }

        private static HashSet<int> ReadAccessibleEnrollmentIds(MySqlConnection connection, User user)
        {
            var ids = new HashSet<int>();
            using (var command = CreateCommand("SELECT e.enrollment_id FROM enrollments e WHERE " + EnrollmentAccess, connection, user))
            using (var reader = command.ExecuteReader())
            {
                while (reader.Read())
                    ids.Add(reader.GetInt32("enrollment_id"));
            }
            EnsureAccount(connection, user);
            return ids;
        }

        // Used for permission revalidation before displaying cached exam data.
        public HashSet<int> GetAccessibleEnrollmentIds()
        {
            User user = RequireSession(false);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccount(connection, user);
                return ReadAccessibleEnrollmentIds(connection, user);
            }
        }

        public List<Examination> GetAllExaminations()
        {
            User user = RequireSession(false);
            var examinations = new List<Examination>();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccount(connection, user);
                string sql = @"
                    SELECT x.examination_id, x.enrollment_id, x.exam_type,
                           x.exam_date, x.exam_time, x.attempt_number, x.status,
                           x.remarks, x.result_recorded_at, x.created_at,
                           e.student_id, s.full_name AS student_name, p.package_name
                    FROM examinations x
                    INNER JOIN enrollments e ON x.enrollment_id = e.enrollment_id
                    INNER JOIN students s ON e.student_id = s.student_id
                    INNER JOIN packages p ON e.package_id = p.package_id
                    WHERE " + EnrollmentAccess + @"
                    ORDER BY x.exam_date DESC, x.exam_time DESC, x.examination_id DESC";
                using (var command = CreateCommand(sql, connection, user))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        examinations.Add(new Examination
                        {
                            ExaminationId = reader.GetInt32("examination_id"),
                            EnrollmentId = reader.GetInt32("enrollment_id"),
                            ExamType = reader.GetString("exam_type"),
                            ExamDate = reader.GetDateTime("exam_date"),
                            ExamTime = (TimeSpan)reader["exam_time"],
                            AttemptNumber = reader.GetInt32("attempt_number"),
                            Status = reader.GetString("status"),
                            Remarks = Convert.ToString(reader["remarks"]),
                            ResultRecordedAt = reader["result_recorded_at"] == DBNull.Value
                                ? (DateTime?)null : reader.GetDateTime("result_recorded_at"),
                            CreatedAt = reader.GetDateTime("created_at"),
                            StudentId = reader.GetInt32("student_id"),
                            StudentName = reader.GetString("student_name"),
                            PackageName = reader.GetString("package_name")
                        });
                    }
                }
                if (user.GetRole() == "Instructor")
                {
                    HashSet<int> allowed = ReadAccessibleEnrollmentIds(connection, user);
                    foreach (Examination exam in examinations)
                        if (!allowed.Contains(exam.EnrollmentId))
                            throw new UnauthorizedAccessException("Enrollment access has changed.");
                }
                else
                    EnsureAccount(connection, user);
                VerifySession(user);
            }
            return examinations;
        }

        // Candidates only: examination eligibility is checked separately before scheduling.
        public List<Enrollment> GetActiveEnrollments()
        {
            User user = RequireSession(true);
            var enrollments = new List<Enrollment>();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccount(connection, user);
                string sql = @"
                    SELECT e.enrollment_id, e.student_id, e.package_id, e.course_fee,
                           e.discount_percent, e.final_fee, e.theory_lessons, e.practical_lessons,
                           e.vehicle_category, e.transmission, e.enrollment_date, e.status,
                           s.full_name AS student_name, s.nic AS student_nic, p.package_name
                    FROM enrollments e
                    INNER JOIN students s ON e.student_id = s.student_id
                    INNER JOIN packages p ON e.package_id = p.package_id
                    WHERE e.status = 'Active' AND s.status = 'Active' AND " + AccountCondition + @"
                    ORDER BY s.full_name, e.enrollment_id DESC";
                using (var command = CreateCommand(sql, connection, user))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        enrollments.Add(new Enrollment
                        {
                            EnrollmentId = reader.GetInt32("enrollment_id"),
                            StudentId = reader.GetInt32("student_id"),
                            PackageId = reader.GetInt32("package_id"),
                            CourseFee = reader.GetDecimal("course_fee"),
                            DiscountPercent = reader.GetDecimal("discount_percent"),
                            FinalFee = reader.GetDecimal("final_fee"),
                            TheoryLessons = reader.GetInt32("theory_lessons"),
                            PracticalLessons = reader.GetInt32("practical_lessons"),
                            VehicleCategory = reader.GetString("vehicle_category"),
                            Transmission = reader.GetString("transmission"),
                            EnrollmentDate = reader.GetDateTime("enrollment_date"),
                            Status = reader.GetString("status"),
                            StudentName = reader.GetString("student_name"),
                            StudentNIC = reader.GetString("student_nic"),
                            PackageName = reader.GetString("package_name")
                        });
                    }
                }
                EnsureAccount(connection, user);
            }
            return enrollments;
        }

        // Eligibility preview only. The scheduling transaction must repeat
        // these checks against current records before inserting an exam.
        public sealed class EligibilityResult
        {
            public int EnrollmentId { get; internal set; }
            public int StudentId { get; internal set; }
            public string StudentName { get; internal set; }
            public string PackageName { get; internal set; }
            public bool Active { get; internal set; }
            public int RequiredTheory { get; internal set; }
            public int RequiredPractical { get; internal set; }
            public int CompletedTheory { get; internal set; }
            public int CompletedPractical { get; internal set; }
            public bool TheoryPassed { get; internal set; }
            public bool PracticalPassed { get; internal set; }
            public bool TheoryScheduled { get; internal set; }
            public bool PracticalScheduled { get; internal set; }

            public string TheoryError
            {
                get
                {
                    if (!Active) return "Student or enrollment is inactive.";
                    if (TheoryPassed) return "Theory examination already passed.";
                    if (TheoryScheduled) return "Theory examination already scheduled.";
                    // A zero-lesson requirement is already satisfied; an exam is still required.
                    if (CompletedTheory < RequiredTheory)
                        return "Required theory lessons are not completed.";
                    return null;
                }
            }

            public string PracticalError
            {
                get
                {
                    if (!Active) return "Student or enrollment is inactive.";
                    if (PracticalPassed) return "Practical examination already passed.";
                    if (PracticalScheduled) return "Practical examination already scheduled.";
                    if (!TheoryPassed) return "Pass the theory examination first.";
                    // Zero practical lessons satisfy the lesson quota, not the theory-pass rule.
                    if (CompletedPractical < RequiredPractical)
                        return "Required practical lessons are not completed.";
                    return null;
                }
            }

            public bool CanScheduleTheory { get { return TheoryError == null; } }
            public bool CanSchedulePractical { get { return PracticalError == null; } }
        }

        // Only Admin and Receptionist may check registration eligibility.
        public EligibilityResult GetEligibility(int enrollmentId)
        {
            if (enrollmentId <= 0)
                throw new ArgumentException("Select a valid enrollment.");

            User user = RequireSession(true);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                EnsureAccount(connection, user);
                EligibilityResult result = ReadEligibility(connection, user, enrollmentId);
                EnsureAccount(connection, user);
                VerifySession(user);
                return result;
            }
        }

        // One SELECT keeps lesson counts and examination flags in the same
        // statement snapshot, without multiplying booking and exam rows.
        private static EligibilityResult ReadEligibility(MySqlConnection connection,
            User user, int enrollmentId, MySqlTransaction transaction = null)
        {
            string sql = @"
                SELECT e.enrollment_id, e.student_id, s.full_name AS student_name,
                       p.package_name, e.theory_lessons, e.practical_lessons,
                       (e.status = 'Active' AND s.status = 'Active') AS is_active,
                       (SELECT COUNT(*) FROM bookings b
                        WHERE b.enrollment_id = e.enrollment_id
                          AND b.lesson_type = 'Theory' AND b.status = 'Completed') AS completed_theory,
                       (SELECT COUNT(*) FROM bookings b
                        WHERE b.enrollment_id = e.enrollment_id
                          AND b.lesson_type = 'Practical' AND b.status = 'Completed') AS completed_practical,
                       EXISTS (SELECT 1 FROM examinations x
                        WHERE x.enrollment_id = e.enrollment_id
                          AND x.exam_type = 'Theory' AND x.status = 'Passed') AS theory_passed,
                       EXISTS (SELECT 1 FROM examinations x
                        WHERE x.enrollment_id = e.enrollment_id
                          AND x.exam_type = 'Practical' AND x.status = 'Passed') AS practical_passed,
                       EXISTS (SELECT 1 FROM examinations x
                        WHERE x.enrollment_id = e.enrollment_id
                          AND x.exam_type = 'Theory' AND x.status = 'Scheduled') AS theory_scheduled,
                       EXISTS (SELECT 1 FROM examinations x
                        WHERE x.enrollment_id = e.enrollment_id
                          AND x.exam_type = 'Practical' AND x.status = 'Scheduled') AS practical_scheduled
                FROM enrollments e
                INNER JOIN students s ON s.student_id = e.student_id
                INNER JOIN packages p ON p.package_id = e.package_id
                WHERE e.enrollment_id = @enrollmentId AND " + EnrollmentAccess;

            using (var command = CreateCommand(sql, connection, user))
            {
                if (transaction != null) command.Transaction = transaction;
                command.Parameters.AddWithValue("@enrollmentId", enrollmentId);
                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                        throw new UnauthorizedAccessException("Enrollment is unavailable or access is denied.");

                    return new EligibilityResult
                    {
                        EnrollmentId = reader.GetInt32("enrollment_id"),
                        StudentId = reader.GetInt32("student_id"),
                        StudentName = reader.GetString("student_name"),
                        PackageName = reader.GetString("package_name"),
                        Active = Convert.ToInt32(reader["is_active"]) == 1,
                        RequiredTheory = reader.GetInt32("theory_lessons"),
                        RequiredPractical = reader.GetInt32("practical_lessons"),
                        CompletedTheory = reader.GetInt32("completed_theory"),
                        CompletedPractical = reader.GetInt32("completed_practical"),
                        TheoryPassed = Convert.ToInt32(reader["theory_passed"]) == 1,
                        PracticalPassed = Convert.ToInt32(reader["practical_passed"]) == 1,
                        TheoryScheduled = Convert.ToInt32(reader["theory_scheduled"]) == 1,
                        PracticalScheduled = Convert.ToInt32(reader["practical_scheduled"]) == 1
                    };
                }
            }
        }
        // A rejected business rule is distinct from an uncertain database failure.
        public sealed class ExaminationValidationException : Exception
        {
            public ExaminationValidationException(string message) : base(message) { }
        }

        // New theory/practical attempts. No attendance data is modified.
        public int ScheduleExamination(int enrollmentId, string examType,
            DateTime examDate, TimeSpan examTime, string remarks)
        {
            User user = RequireSession(true);
            if (enrollmentId <= 0 || (examType != "Theory" && examType != "Practical"))
                throw new ExaminationValidationException("Select a valid enrollment and exam type.");
            remarks = (remarks ?? string.Empty).Trim();
            if (remarks.Length > 500)
                throw new ExaminationValidationException("Remarks cannot exceed 500 characters.");
            examDate = examDate.Date;
            if (examDate.Year < 1000 || examTime < TimeSpan.Zero ||
                examTime >= TimeSpan.FromDays(1) || examTime.Ticks % TimeSpan.TicksPerMinute != 0 ||
                examDate.Add(examTime) <= DateTime.Now)
                throw new ExaminationValidationException("Select a valid future examination date and time.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var tx = connection.BeginTransaction(IsolationLevel.ReadCommitted))
                {
                    try
                    {
                        // Lock account, student, then enrollment (shared payment/booking order).
                        using (var command = CreateCommand(@"
                            SELECT user_id FROM users WHERE user_id = @userId
                            AND role = @role AND role IN ('Admin','Receptionist')
                            AND status = 'Active' FOR UPDATE", connection, user))
                        {
                            command.Transaction = tx;
                            if (command.ExecuteScalar() == null)
                                throw new UnauthorizedAccessException("Account access is unavailable.");
                        }

                        int studentId;
                        using (var command = new MySqlCommand(
                            "SELECT student_id FROM enrollments WHERE enrollment_id = @id", connection, tx))
                        {
                            command.Parameters.AddWithValue("@id", enrollmentId);
                            object value = command.ExecuteScalar();
                            if (value == null || value == DBNull.Value)
                                throw new ExaminationValidationException("Enrollment is unavailable.");
                            studentId = Convert.ToInt32(value);
                        }
                        using (var command = new MySqlCommand(
                            "SELECT status FROM students WHERE student_id = @id FOR UPDATE", connection, tx))
                        {
                            command.Parameters.AddWithValue("@id", studentId);
                            if (Convert.ToString(command.ExecuteScalar()) != "Active")
                                throw new ExaminationValidationException("Student is not active.");
                        }
                        using (var command = new MySqlCommand(@"
                            SELECT student_id, enrollment_date, status FROM enrollments
                            WHERE enrollment_id = @id FOR UPDATE", connection, tx))
                        {
                            command.Parameters.AddWithValue("@id", enrollmentId);
                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read() || reader.GetInt32("student_id") != studentId ||
                                    reader.GetString("status") != "Active")
                                    throw new ExaminationValidationException("Enrollment is no longer active.");
                                if (examDate < reader.GetDateTime("enrollment_date").Date)
                                    throw new ExaminationValidationException("Exam date cannot precede enrollment.");
                            }
                        }

                        // Recalculate eligibility inside this same transaction.
                        EligibilityResult eligibility = ReadEligibility(connection, user, enrollmentId, tx);
                        string error = examType == "Theory" ? eligibility.TheoryError : eligibility.PracticalError;
                        if (error != null) throw new ExaminationValidationException(error);

                        // Exam durations are not part of the current schema or agreed scope.
                        // This is an exact start-time check, not an overlap check.
                        // Student cannot have two scheduled exams starting at the same time,
                        // even if the exams belong to different enrollments.
                        using (var command = new MySqlCommand(@"
                            SELECT COUNT(*) FROM examinations x
                            INNER JOIN enrollments e ON e.enrollment_id = x.enrollment_id
                            WHERE e.student_id = @studentId AND x.status = 'Scheduled'
                            AND x.exam_date = @date AND x.exam_time = @time", connection, tx))
                        {
                            command.Parameters.AddWithValue("@studentId", studentId);
                            command.Parameters.AddWithValue("@date", examDate);
                            command.Parameters.AddWithValue("@time", examTime);
                            if (Convert.ToInt64(command.ExecuteScalar()) > 0)
                                throw new ExaminationValidationException("This student already has an exam at that time.");
                        }
                        int attempt;
                        using (var command = new MySqlCommand(@"
                            SELECT COALESCE(MAX(attempt_number), 0) FROM examinations
                            WHERE enrollment_id = @id AND exam_type = @type", connection, tx))
                        {
                            command.Parameters.AddWithValue("@id", enrollmentId);
                            command.Parameters.AddWithValue("@type", examType);
                            attempt = checked(Convert.ToInt32(command.ExecuteScalar()) + 1);
                        }
                        if (examDate.Add(examTime) <= DateTime.Now)
                            throw new ExaminationValidationException("The selected exam time has passed.");
                        VerifySession(user);
                        int id;
                        using (var command = new MySqlCommand(@"
                            INSERT INTO examinations
                            (enrollment_id, exam_type, exam_date, exam_time, attempt_number, status, remarks)
                            VALUES (@id, @type, @date, @time, @attempt, 'Scheduled', @remarks)", connection, tx))
                        {
                            command.Parameters.AddWithValue("@id", enrollmentId);
                            command.Parameters.AddWithValue("@type", examType);
                            command.Parameters.AddWithValue("@date", examDate);
                            command.Parameters.AddWithValue("@time", examTime);
                            command.Parameters.AddWithValue("@attempt", attempt);
                            command.Parameters.AddWithValue("@remarks", remarks.Length == 0 ? (object)DBNull.Value : remarks);
                            if (command.ExecuteNonQuery() != 1)
                                throw new InvalidOperationException("Examination insert did not complete.");
                            id = checked((int)command.LastInsertedId);
                        }
                        VerifySession(user);
                        tx.Commit();
                        return id;
                    }
                    catch
                    {
                        try { tx.Rollback(); } catch { }
                        throw;
                    }
                }
            }
        }
    }
}
