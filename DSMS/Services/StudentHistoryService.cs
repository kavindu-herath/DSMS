using System;
using System.Data;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class StudentHistoryService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();


        // Validate User Permissions

        private void EnsurePermission()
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
        }


        // Validate Active Account

        private void ValidateAccount(
            MySqlConnection connection,
            MySqlTransaction transaction,
            User user)
        {
            const string sql = @"
                SELECT COUNT(*)
                FROM users
                WHERE user_id = @userId
                  AND role = @role
                  AND status = 'Active'";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@userId", user.UserId);

                command.Parameters.AddWithValue(
                    "@role", user.GetRole());

                if (Convert.ToInt32(
                    command.ExecuteScalar()) != 1)
                {
                    throw new UnauthorizedAccessException(
                        "Account access denied.");
                }
            }
        }


        // Retrieve Complete Student History

        public StudentHistoryData GetStudentHistory(int studentId)
        {
            EnsurePermission();

            if (studentId <= 0)
            {
                throw new ArgumentException(
                    "Invalid student ID.");
            }

            User user = Session.CurrentUser;

            StudentHistoryData data =
                new StudentHistoryData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                using (var transaction =
                    connection.BeginTransaction(
                        IsolationLevel.RepeatableRead))
                {
                    ValidateAccount(
                        connection, transaction, user);

                    LoadStudentDetails(
                        connection, transaction,
                        studentId, data);

                    LoadEnrollments(
                        connection, transaction,
                        studentId, data);

                    LoadLessons(
                        connection, transaction,
                        studentId, data);

                    LoadPayments(
                        connection, transaction,
                        studentId, data);

                    LoadExaminations(
                        connection, transaction,
                        studentId, data);

                    transaction.Commit();
                }

                ValidateAccount(
                    connection, null, user);

                if (!object.ReferenceEquals(
                    Session.CurrentUser, user))
                {
                    throw new UnauthorizedAccessException(
                        "Session access has changed.");
                }

                EnsurePermission();
            }

            return data;
        }

        // Load Student Personal Details

        private void LoadStudentDetails(
            MySqlConnection connection,
            MySqlTransaction transaction,
            int studentId,
            StudentHistoryData data)
        {
            const string sql = @"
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

                WHERE student_id = @studentId";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                using (var reader =
                    command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            "Student record not found.");
                    }

                    data.StudentDetails = new Student
                    {
                        StudentId =
                            reader.GetInt32("student_id"),

                        FullName =
                            reader.GetString("full_name"),

                        NIC =
                            reader.GetString("nic"),

                        DateOfBirth =
                            reader.GetDateTime(
                                "date_of_birth"),

                        Gender =
                            reader.GetString("gender"),

                        Phone =
                            reader.GetString("phone"),

                        Email =
                            Convert.ToString(reader["email"]),

                        Address =
                            Convert.ToString(reader["address"]),

                        RegistrationDate =
                            reader.GetDateTime(
                                "registration_date"),

                        Status =
                            reader.GetString("status")
                    };
                }
            }
        }

        // Load Course Enrollment History

        private void LoadEnrollments(
            MySqlConnection connection,
            MySqlTransaction transaction,
            int studentId,
            StudentHistoryData data)
        {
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

                    p.package_name

                FROM enrollments e

                INNER JOIN packages p
                    ON e.package_id = p.package_id

                WHERE e.student_id = @studentId

                ORDER BY
                    e.enrollment_date DESC,
                    e.enrollment_id DESC";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                using (var reader =
                    command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Enrollment enrollment =
                            new Enrollment
                            {
                                EnrollmentId =
                                reader.GetInt32(
                                    "enrollment_id"),

                                StudentId =
                                reader.GetInt32(
                                    "student_id"),

                                PackageId =
                                reader.GetInt32(
                                    "package_id"),

                                PackageName =
                                reader.GetString(
                                    "package_name"),

                                CourseFee =
                                reader.GetDecimal(
                                    "course_fee"),

                                DiscountPercent =
                                reader.GetDecimal(
                                    "discount_percent"),

                                FinalFee =
                                reader.GetDecimal(
                                    "final_fee"),

                                TheoryLessons =
                                reader.GetInt32(
                                    "theory_lessons"),

                                PracticalLessons =
                                reader.GetInt32(
                                    "practical_lessons"),

                                VehicleCategory =
                                reader.GetString(
                                    "vehicle_category"),

                                Transmission =
                                reader.GetString(
                                    "transmission"),

                                EnrollmentDate =
                                reader.GetDateTime(
                                    "enrollment_date"),

                                Status =
                                reader.GetString(
                                    "status")
                            };

                        data.Enrollments.Add(enrollment);
                    }
                }
            }
        }

        // Load Lesson and Attendance History

        private void LoadLessons(
            MySqlConnection connection,
            MySqlTransaction transaction,
            int studentId,
            StudentHistoryData data)
        {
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

                    i.full_name AS instructor_name,

                    v.registration_number

                FROM bookings b

                INNER JOIN enrollments e
                    ON b.enrollment_id =
                       e.enrollment_id

                INNER JOIN instructors i
                    ON b.instructor_id =
                       i.instructor_id

                LEFT JOIN vehicles v
                    ON b.vehicle_id =
                       v.vehicle_id

                WHERE e.student_id = @studentId

                ORDER BY
                    b.booking_date DESC,
                    b.start_time DESC,
                    b.booking_id DESC";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@studentId", studentId);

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

                            InstructorName =
                                reader.GetString(
                                    "instructor_name"),

                            RegistrationNumber =
                                Convert.ToString(
                                    reader[
                                    "registration_number"]),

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
                                    "status"),

                            SkillRating =
                                Convert.ToString(
                                    reader["skill_rating"]),

                            Feedback =
                                Convert.ToString(
                                    reader["feedback"])
                        };

                        data.Lessons.Add(booking);
                    }
                }
            }
        }

        // Load Student Payment History

        private void LoadPayments(
            MySqlConnection connection,
            MySqlTransaction transaction,
            int studentId,
            StudentHistoryData data)
        {
            const string sql = @"
                SELECT
                    p.payment_id,
                    p.enrollment_id,
                    p.amount,
                    p.payment_method,
                    p.reference_number,
                    p.payment_date,
                    p.received_by_user_id,

                    cp.package_name,

                    u.full_name AS received_by_name

                FROM payments p

                INNER JOIN enrollments e
                    ON p.enrollment_id =
                       e.enrollment_id

                INNER JOIN packages cp
                    ON e.package_id =
                       cp.package_id

                INNER JOIN users u
                    ON p.received_by_user_id =
                       u.user_id

                WHERE e.student_id = @studentId

                ORDER BY
                    p.payment_date DESC,
                    p.payment_id DESC";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                using (var reader =
                    command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Payment payment = new Payment
                        {
                            PaymentId =
                                reader.GetInt32(
                                    "payment_id"),

                            EnrollmentId =
                                reader.GetInt32(
                                    "enrollment_id"),

                            Amount =
                                reader.GetDecimal(
                                    "amount"),

                            PaymentMethod =
                                reader.GetString(
                                    "payment_method"),

                            ReferenceNumber =
                                Convert.ToString(
                                    reader[
                                    "reference_number"]),

                            PaymentDate =
                                reader.GetDateTime(
                                    "payment_date"),

                            ReceivedByUserId =
                                reader.GetInt32(
                                    "received_by_user_id"),

                            PackageName =
                                reader.GetString(
                                    "package_name"),

                            ReceivedByName =
                                reader.GetString(
                                    "received_by_name")
                        };

                        data.Payments.Add(payment);
                    }
                }
            }
        }

        // Load Student Examination History

        private void LoadExaminations(
            MySqlConnection connection,
            MySqlTransaction transaction,
            int studentId,
            StudentHistoryData data)
        {
            const string sql = @"
                SELECT
                    x.examination_id,
                    x.enrollment_id,
                    x.exam_type,
                    x.exam_date,
                    x.exam_time,
                    x.attempt_number,
                    x.status,
                    x.remarks,
                    x.result_recorded_at,
                    x.created_at,
                    e.student_id,
                    s.full_name AS student_name,
                    p.package_name

                FROM examinations x

                INNER JOIN enrollments e
                    ON x.enrollment_id = e.enrollment_id

                INNER JOIN students s
                    ON e.student_id = s.student_id

                INNER JOIN packages p
                    ON e.package_id = p.package_id

                WHERE e.student_id = @studentId

                ORDER BY
                    x.exam_date DESC,
                    x.exam_time DESC,
                    x.examination_id DESC";

            using (var command =
                new MySqlCommand(
                    sql, connection, transaction))
            {
                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                using (var reader =
                    command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Examination examination =
                            new Examination
                            {
                                ExaminationId =
                                    reader.GetInt32(
                                        "examination_id"),

                                EnrollmentId =
                                    reader.GetInt32(
                                        "enrollment_id"),

                                StudentId =
                                    reader.GetInt32(
                                        "student_id"),

                                StudentName =
                                    reader.GetString(
                                        "student_name"),

                                PackageName =
                                    reader.GetString(
                                        "package_name"),

                                ExamType =
                                    reader.GetString(
                                        "exam_type"),

                                ExamDate =
                                    reader.GetDateTime(
                                        "exam_date"),

                                ExamTime =
                                    (TimeSpan)
                                    reader["exam_time"],

                                AttemptNumber =
                                    reader.GetInt32(
                                        "attempt_number"),

                                Status =
                                    reader.GetString(
                                        "status"),

                                Remarks =
                                    Convert.ToString(
                                        reader["remarks"]),

                                ResultRecordedAt =
                                    reader["result_recorded_at"]
                                        == DBNull.Value
                                    ? (DateTime?)null
                                    : reader.GetDateTime(
                                        "result_recorded_at"),

                                CreatedAt =
                                    reader.GetDateTime(
                                        "created_at")
                            };

                        data.Examinations.Add(
                            examination);
                    }
                }
            }
        }



    }
}
