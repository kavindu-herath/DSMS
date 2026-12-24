using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;
using System.Data;
using System.Threading.Tasks;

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

        private static readonly string[] ShortDays =
{
    "Mon", "Tue", "Wed", "Thu",
    "Fri", "Sat", "Sun"
};

        private static readonly string[] FullDays =
        {
    "Monday", "Tuesday", "Wednesday",
    "Thursday", "Friday", "Saturday", "Sunday"
};

        private static int GetDayIndex(string value)
        {
            string day = (value ?? string.Empty).Trim();

            int index = Array.FindIndex(
                ShortDays,
                d => string.Equals(
                    d, day,
                    StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                index = Array.FindIndex(
                    FullDays,
                    d => string.Equals(
                        d, day,
                        StringComparison.OrdinalIgnoreCase));
            }

            return index;
        }

        private static bool IsInstructorWorkingDay(
            Instructor instructor,
            DateTime date)
        {
            if (instructor == null)
                return false;

            int selectedDay =
                ((int)date.DayOfWeek + 6) % 7;

            string raw =
                (instructor.WorkingDays ?? string.Empty)
                .Replace('–', '-')
                .Replace('—', '-');

            foreach (string part in raw.Split(','))
            {
                string[] range = part.Trim().Split('-');

                int first = GetDayIndex(range[0]);

                if (first < 0)
                    continue;

                if (range.Length == 1 &&
                    first == selectedDay)
                {
                    return true;
                }

                if (range.Length != 2)
                    continue;

                int last = GetDayIndex(range[1]);

                if (last >= first &&
                    selectedDay >= first &&
                    selectedDay <= last)
                {
                    return true;
                }
            }

            return false;
        }

        public static string GetAvailabilityError(
            Instructor instructor,
            DateTime lessonStart,
            DateTime now)
        {
            TimeSpan openingTime = TimeSpan.FromHours(8);
            TimeSpan closingTime = TimeSpan.FromHours(17);
            TimeSpan duration = TimeSpan.FromHours(1);

            if (instructor == null ||
                instructor.Status != "Active")
            {
                return "Select an active instructor.";
            }

            if (lessonStart <= now)
            {
                return "Select a future lesson time.";
            }

            if (!IsInstructorWorkingDay(
                instructor, lessonStart.Date))
            {
                return "The instructor does not work on this day.";
            }

            TimeSpan start = lessonStart.TimeOfDay;
            TimeSpan end = start.Add(duration);

            if (start < openingTime ||
                end > closingTime)
            {
                return "The lesson is outside school operating hours.";
            }

            if (start < instructor.StartTime ||
                end > instructor.EndTime)
            {
                return "The lesson is outside the instructor's working hours.";
            }

            if ((start - openingTime).Ticks %
                duration.Ticks != 0)
            {
                return "Select a valid one-hour lesson slot.";
            }

            return null;
        }

        private T ExecuteBookingTransaction<T>(
    Func<MySqlConnection, MySqlTransaction, T> action)
        {
            EnsurePermission();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                using (var transaction =
                    connection.BeginTransaction(
                        IsolationLevel.ReadCommitted))
                {
                    try
                    {
                        T result = action(
                            connection,
                            transaction);

                        transaction.Commit();

                        return result;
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
            }
        }

        private static int LockRequiredRow(
         MySqlConnection connection,
         MySqlTransaction transaction,
         string sql,
         int id,
         string errorMessage)
        {
            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@id", id);

                object result = command.ExecuteScalar();

                if (result == null ||
                    result == DBNull.Value)
                {
                    throw new InvalidOperationException(
                        errorMessage);
                }

                return Convert.ToInt32(result);
            }
        }

        private static int LockBookingResources(
    MySqlConnection connection,
    MySqlTransaction transaction,
    int enrollmentId,
    int instructorId,
    int? vehicleId)
        {
            int studentId;

            // Read student ID without locking enrollment.

            using (var command = new MySqlCommand(
                @"SELECT student_id
          FROM enrollments
          WHERE enrollment_id = @id",
                connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@id", enrollmentId);

                object result = command.ExecuteScalar();

                if (result == null ||
                    result == DBNull.Value)
                {
                    throw new InvalidOperationException(
                        "The enrollment no longer exists.");
                }

                studentId = Convert.ToInt32(result);
            }

            // 1. Lock Student

            LockRequiredRow(
                connection,
                transaction,
                @"SELECT student_id
          FROM students
          WHERE student_id = @id
          FOR UPDATE",
                studentId,
                "The student no longer exists.");

            // 2. Lock Enrollment

            int lockedStudentId = LockRequiredRow(
                connection,
                transaction,
                @"SELECT student_id
          FROM enrollments
          WHERE enrollment_id = @id
          FOR UPDATE",
                enrollmentId,
                "The enrollment no longer exists.");

            // Revalidate enrollment ownership.

            if (lockedStudentId != studentId)
            {
                throw new InvalidOperationException(
                    "Enrollment details have changed. Refresh and retry.");
            }

            // 3. Lock Instructor

            LockRequiredRow(
                connection,
                transaction,
                @"SELECT instructor_id
          FROM instructors
          WHERE instructor_id = @id
          FOR UPDATE",
                instructorId,
                "The instructor no longer exists.");

            // 4. Lock Vehicle

            if (vehicleId.HasValue)
            {
                LockRequiredRow(
                    connection,
                    transaction,
                    @"SELECT vehicle_id
              FROM vehicles
              WHERE vehicle_id = @id
              FOR UPDATE",
                    vehicleId.Value,
                    "The vehicle no longer exists.");
            }

            return studentId;
        }

        private static bool IsMatchingValue(string first,string second)
        {
            return !string.IsNullOrWhiteSpace(first) &&
                   !string.IsNullOrWhiteSpace(second) &&
                   string.Equals(
                       first.Trim(),
                       second.Trim(),
                       StringComparison.OrdinalIgnoreCase);
        }

        private static void ValidateBookingInTransaction(
                    MySqlConnection connection,
                    MySqlTransaction transaction,
                    int enrollmentId,
                    int studentId,
                    int instructorId,
                    int? vehicleId,
                     string lessonType,
                    DateTime start,
        int excludedBookingId = 0)
         {
            if (lessonType != "Theory" &&
                lessonType != "Practical")
            {
                throw new InvalidOperationException(
                    "Invalid lesson type.");
            }

            if ((lessonType == "Practical") != vehicleId.HasValue)
            {
                throw new InvalidOperationException(
                    "Invalid vehicle selection.");
            }

            const string sql = @"
        SELECT
            e.status AS enrollment_status,
            s.status AS student_status,
            e.enrollment_date,
            e.vehicle_category AS enrollment_category,
            e.transmission AS enrollment_transmission,

            CASE
                WHEN @lessonType = 'Theory'
                THEN e.theory_lessons
                ELSE e.practical_lessons
            END AS allocated_lessons,

            i.status AS instructor_status,
            i.vehicle_category AS instructor_category,
            i.working_days,
            i.start_time,
            i.end_time,

            v.status AS vehicle_status,
            v.vehicle_category,
            v.transmission

        FROM enrollments e

        INNER JOIN students s
            ON e.student_id = s.student_id

        INNER JOIN instructors i
            ON i.instructor_id = @instructorId

        LEFT JOIN vehicles v
            ON v.vehicle_id = @vehicleId

        WHERE e.enrollment_id = @enrollmentId
            AND e.student_id = @studentId";

            int allocatedLessons;

            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@enrollmentId", enrollmentId);

                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                command.Parameters.AddWithValue(
                    "@instructorId", instructorId);

                command.Parameters.AddWithValue(
                    "@vehicleId",
                    vehicleId.HasValue
                        ? (object)vehicleId.Value
                        : DBNull.Value);

                command.Parameters.AddWithValue(
                    "@lessonType", lessonType);

                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            "Booking details are no longer available.");
                    }

                    if (reader.GetString("enrollment_status") != "Active" ||
                        reader.GetString("student_status") != "Active")
                    {
                        throw new InvalidOperationException(
                            "The student and enrollment must be active.");
                    }

                    if (start.Date <
                        reader.GetDateTime("enrollment_date").Date)
                    {
                        throw new InvalidOperationException(
                            "The lesson date cannot be before enrollment.");
                    }

                    string category =
                        reader.GetString("enrollment_category");

                    string transmission =
                        reader.GetString("enrollment_transmission");

                    Instructor instructor = new Instructor
                    {
                        InstructorId = instructorId,

                        Status =
                            reader.GetString("instructor_status"),

                        VehicleCategory =
                            reader.GetString("instructor_category"),

                        WorkingDays =
                            Convert.ToString(reader["working_days"]),

                        StartTime =
                            (TimeSpan)reader["start_time"],

                        EndTime =
                            (TimeSpan)reader["end_time"]
                    };

                    if (!IsMatchingValue(
                        category, instructor.VehicleCategory))
                    {
                        throw new InvalidOperationException(
                            "The instructor category is incompatible.");
                    }

                    string availabilityError =
                        GetAvailabilityError(
                            instructor, start, DateTime.Now);

                    if (availabilityError != null)
                    {
                        throw new InvalidOperationException(
                            availabilityError);
                    }

                    if (lessonType == "Practical")
                    {
                        if (reader["vehicle_status"] == DBNull.Value ||
                            reader.GetString("vehicle_status") != "Available")
                        {
                            throw new InvalidOperationException(
                                "The selected vehicle is unavailable.");
                        }

                        if (!IsMatchingValue(
                            category,
                            reader.GetString("vehicle_category")))
                        {
                            throw new InvalidOperationException(
                                "The vehicle category is incompatible.");
                        }

                        if (!IsMatchingValue(
                            transmission,
                            reader.GetString("transmission")))
                        {
                            throw new InvalidOperationException(
                                "The vehicle transmission is incompatible.");
                        }
                    }

                    allocatedLessons =
                        reader.GetInt32("allocated_lessons");
                }
            }

            ValidateBookingLimitsAndConflicts( connection,transaction,enrollmentId, studentId,instructorId,vehicleId, lessonType,start, allocatedLessons, excludedBookingId);
        }

        private static void ValidateBookingLimitsAndConflicts(
                    MySqlConnection connection,
                    MySqlTransaction transaction,
                    int enrollmentId,
                    int studentId,
                    int instructorId,
                    int? vehicleId,
                    string lessonType,
                    DateTime start,
                    int allocatedLessons,
                    int excludedBookingId)

        {
            const string sql = @"
    SELECT

    (
        SELECT COUNT(*)
        FROM bookings
        WHERE enrollment_id = @enrollmentId
            AND lesson_type = @lessonType
            AND booking_id <> @excludedBookingId
            AND status IN ('Scheduled', 'Completed')
    ) AS used_lessons,

    (
        SELECT COUNT(*)
        FROM bookings
        WHERE instructor_id = @instructorId
            AND booking_date = @bookingDate
            AND booking_id <> @excludedBookingId
            AND status IN ('Scheduled', 'Completed')
            AND start_time < @endTime
            AND end_time > @startTime
    ) AS instructor_conflicts,

    (
        SELECT COUNT(*)
        FROM bookings
        WHERE vehicle_id = @vehicleId
            AND booking_date = @bookingDate
            AND booking_id <> @excludedBookingId
            AND status IN ('Scheduled', 'Completed')
            AND start_time < @endTime
            AND end_time > @startTime
    ) AS vehicle_conflicts,

    (
        SELECT COUNT(*)
        FROM bookings b
        INNER JOIN enrollments e
            ON b.enrollment_id = e.enrollment_id
        WHERE e.student_id = @studentId
            AND b.booking_date = @bookingDate
            AND b.booking_id <> @excludedBookingId
            AND b.status IN ('Scheduled', 'Completed')
            AND b.start_time < @endTime
            AND b.end_time > @startTime
    ) AS student_conflicts";


            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@enrollmentId", enrollmentId);
                command.Parameters.AddWithValue(
                    "@excludedBookingId",excludedBookingId);

                command.Parameters.AddWithValue(
                    "@studentId", studentId);

                command.Parameters.AddWithValue(
                    "@instructorId", instructorId);

                command.Parameters.AddWithValue(
                    "@vehicleId",
                    vehicleId.HasValue
                        ? (object)vehicleId.Value
                        : DBNull.Value);

                command.Parameters.AddWithValue(
                    "@lessonType", lessonType);

                command.Parameters.Add(
                    "@bookingDate",
                    MySqlDbType.Date).Value = start.Date;

                command.Parameters.Add(
                    "@startTime",
                    MySqlDbType.Time).Value = start.TimeOfDay;

                command.Parameters.Add(
                    "@endTime",
                    MySqlDbType.Time).Value =
                        start.AddHours(1).TimeOfDay;

                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            "Unable to validate booking availability.");
                    }

                    if (reader.GetInt64("used_lessons") >=
                        allocatedLessons)
                    {
                        throw new InvalidOperationException(
                            "No remaining lessons are available.");
                    }

                    if (reader.GetInt64("instructor_conflicts") > 0)
                    {
                        throw new InvalidOperationException(
                            "The instructor is already booked.");
                    }

                    if (reader.GetInt64("vehicle_conflicts") > 0)
                    {
                        throw new InvalidOperationException(
                            "The vehicle is already booked.");
                    }

                    if (reader.GetInt64("student_conflicts") > 0)
                    {
                        throw new InvalidOperationException(
                            "The student is already booked.");
                    }
                }
            }
        }

        private static Booking ReadBookingForChange(
    MySqlConnection connection,
    MySqlTransaction transaction,
    int bookingId,
    bool lockRow)
        {
            string sql = @"
        SELECT
            booking_id,
            enrollment_id,
            instructor_id,
            vehicle_id,
            lesson_type,
            booking_date,
            start_time,
            end_time,
            status
        FROM bookings
        WHERE booking_id = @bookingId";

            if (lockRow)
            {
                sql += " FOR UPDATE";
            }

            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@bookingId", bookingId);

                using (var reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        throw new InvalidOperationException(
                            "The booking no longer exists.");
                    }

                    return new Booking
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
                            reader.GetString("status")
                    };
                }
            }
        }

        public void RescheduleBooking(
    int bookingId,
    DateTime expectedStart,
    DateTime newStart)
        {
            EnsurePermission();

            if (bookingId <= 0)
            {
                throw new ArgumentException(
                    "Invalid booking ID.");
            }

            ExecuteBookingTransaction<int>(
                (connection, transaction) =>
                {
                    Booking original = ReadBookingForChange(
                        connection,
                        transaction,
                        bookingId,
                        false);

                    int studentId = LockBookingResources(
                        connection,
                        transaction,
                        original.EnrollmentId,
                        original.InstructorId,
                        original.VehicleId);

                    Booking booking = ReadBookingForChange(
                        connection,
                        transaction,
                        bookingId,
                        true);

                    if (booking.EnrollmentId != original.EnrollmentId ||
                        booking.InstructorId != original.InstructorId ||
                        booking.VehicleId != original.VehicleId ||
                        booking.LessonType != original.LessonType)
                    {
                        throw new InvalidOperationException(
                            "Booking details have changed. Refresh and retry.");
                    }

                    if (booking.Status != "Scheduled")
                    {
                        throw new InvalidOperationException(
                            "Only scheduled bookings can be rescheduled.");
                    }

                    DateTime oldStart =
                        booking.BookingDate.Date.Add(
                            booking.StartTime);

                    if (oldStart != expectedStart)
                    {
                        throw new InvalidOperationException(
                            "The booking schedule has changed. Refresh and retry.");
                    }

                    if (oldStart <= DateTime.Now)
                    {
                        throw new InvalidOperationException(
                            "Past bookings cannot be rescheduled.");
                    }

                    if (newStart == oldStart)
                    {
                        throw new InvalidOperationException(
                            "Select a different date or time.");
                    }

                    ValidateBookingInTransaction(
                        connection,
                        transaction,
                        booking.EnrollmentId,
                        studentId,
                        booking.InstructorId,
                        booking.VehicleId,
                        booking.LessonType,
                        newStart,
                        bookingId);

                    return UpdateBookingSchedule(
                        connection,
                        transaction,
                        bookingId,
                        newStart);
                });
        }

        private static int UpdateBookingSchedule(
    MySqlConnection connection,
    MySqlTransaction transaction,
    int bookingId,
    DateTime newStart)
        {
            const string sql = @"
        UPDATE bookings
        SET
            booking_date = @bookingDate,
            start_time = @startTime,
            end_time = @endTime
        WHERE booking_id = @bookingId
            AND status = 'Scheduled'";

            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@bookingId", bookingId);

                command.Parameters.Add(
                    "@bookingDate",
                    MySqlDbType.Date).Value =
                        newStart.Date;

                command.Parameters.Add(
                    "@startTime",
                    MySqlDbType.Time).Value =
                        newStart.TimeOfDay;

                command.Parameters.Add(
                    "@endTime",
                    MySqlDbType.Time).Value =
                        newStart.AddHours(1).TimeOfDay;

                int affectedRows =
                    command.ExecuteNonQuery();

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Unable to reschedule the booking.");
                }

                return affectedRows;
            }
        }

        public void CancelBooking(
    int bookingId,
    DateTime expectedStart)
        {
            EnsurePermission();

            if (bookingId <= 0)
            {
                throw new ArgumentException(
                    "Invalid booking ID.");
            }

            ExecuteBookingTransaction<int>(
                (connection, transaction) =>
                {
                    Booking original = ReadBookingForChange(
                        connection,
                        transaction,
                        bookingId,
                        false);

                    LockBookingResources(
                        connection,
                        transaction,
                        original.EnrollmentId,
                        original.InstructorId,
                        original.VehicleId);

                    Booking booking = ReadBookingForChange(
                        connection,
                        transaction,
                        bookingId,
                        true);

                    if (booking.EnrollmentId != original.EnrollmentId ||
                        booking.InstructorId != original.InstructorId ||
                        booking.VehicleId != original.VehicleId ||
                        booking.LessonType != original.LessonType)
                    {
                        throw new InvalidOperationException(
                            "Booking details have changed. Refresh and retry.");
                    }

                    if (booking.Status != "Scheduled")
                    {
                        throw new InvalidOperationException(
                            "Only scheduled bookings can be cancelled.");
                    }

                    DateTime bookingStart =
                        booking.BookingDate.Date.Add(
                            booking.StartTime);

                    if (bookingStart != expectedStart)
                    {
                        throw new InvalidOperationException(
                            "The booking schedule has changed. Refresh and retry.");
                    }

                    if (bookingStart <= DateTime.Now)
                    {
                        throw new InvalidOperationException(
                            "Past bookings cannot be cancelled.");
                    }

                    return UpdateBookingStatusToCancelled(
                        connection,
                        transaction,
                        bookingId);
                });
        }

        private static int UpdateBookingStatusToCancelled(
                MySqlConnection connection,
                MySqlTransaction transaction,
                int bookingId)
        {
            const string sql = @"
        UPDATE bookings
        SET status = 'Cancelled'
        WHERE booking_id = @bookingId
            AND status = 'Scheduled'";

            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@bookingId", bookingId);

                int affectedRows =
                    command.ExecuteNonQuery();

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Unable to cancel the booking.");
                }

                return affectedRows;
            }
        }



        public int CreateBooking(
            int enrollmentId,
            int instructorId,
            int? vehicleId,
            string lessonType,
            DateTime start)
        {
            EnsurePermission();

            if (enrollmentId <= 0 ||
                instructorId <= 0)
            {
                throw new ArgumentException(
                    "Invalid booking details.");
            }

            if (lessonType != "Theory" &&
                lessonType != "Practical")
            {
                throw new ArgumentException(
                    "Invalid lesson type.");
            }

            if ((lessonType == "Practical") != vehicleId.HasValue ||
                (vehicleId.HasValue && vehicleId.Value <= 0))
            {
                throw new ArgumentException(
                    "Invalid vehicle selection.");
            }

            return ExecuteBookingTransaction<int>(
                (connection, transaction) =>
                {
                    int studentId = LockBookingResources(
                        connection,
                        transaction,
                        enrollmentId,
                        instructorId,
                        vehicleId);

                    ValidateBookingInTransaction(
                        connection,
                        transaction,
                        enrollmentId,
                        studentId,
                        instructorId,
                        vehicleId,
                        lessonType,
                        start);

                    return InsertBooking(
                        connection,
                        transaction,
                        enrollmentId,
                        instructorId,
                        vehicleId,
                        lessonType,
                        start);
                });
        }

        private static int InsertBooking(
    MySqlConnection connection,
    MySqlTransaction transaction,
    int enrollmentId,
    int instructorId,
    int? vehicleId,
    string lessonType,
    DateTime start)
        {
            const string sql = @"
        INSERT INTO bookings
        (
            enrollment_id,
            instructor_id,
            vehicle_id,
            lesson_type,
            booking_date,
            start_time,
            end_time,
            status
        )
        VALUES
        (
            @enrollmentId,
            @instructorId,
            @vehicleId,
            @lessonType,
            @bookingDate,
            @startTime,
            @endTime,
            'Scheduled'
        )";

            using (var command =
                new MySqlCommand(sql, connection))
            {
                command.Transaction = transaction;

                command.Parameters.AddWithValue(
                    "@enrollmentId", enrollmentId);

                command.Parameters.AddWithValue(
                    "@instructorId", instructorId);

                command.Parameters.AddWithValue(
                    "@vehicleId",
                    vehicleId.HasValue
                        ? (object)vehicleId.Value
                        : DBNull.Value);

                command.Parameters.AddWithValue(
                    "@lessonType", lessonType);

                command.Parameters.Add(
                    "@bookingDate",
                    MySqlDbType.Date).Value = start.Date;

                command.Parameters.Add(
                    "@startTime",
                    MySqlDbType.Time).Value =
                        start.TimeOfDay;

                command.Parameters.Add(
                    "@endTime",
                    MySqlDbType.Time).Value =
                        start.AddHours(1).TimeOfDay;

                int affectedRows =
                    command.ExecuteNonQuery();

                if (affectedRows != 1)
                {
                    throw new InvalidOperationException(
                        "Unable to save the booking.");
                }

                return Convert.ToInt32(
                    command.LastInsertedId);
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

        private void EnsureScheduleAuthorization(
            MySqlConnection connection,
            InstructorUser instructor,
            int userId,
            int instructorId)
        {
            if (instructor == null ||
                !object.ReferenceEquals(
                    Session.CurrentUser, instructor) ||
                instructor.GetRole() != "Instructor" ||
                userId <= 0 ||
                instructorId <= 0 ||
                instructor.UserId != userId ||
                instructor.InstructorId != instructorId)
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
                command.Parameters.AddWithValue(
                    "@userId", userId);

                command.Parameters.AddWithValue(
                    "@instructorId", instructorId);

                if (Convert.ToInt32(
                    command.ExecuteScalar()) != 1)
                {
                    throw new UnauthorizedAccessException(
                        "An active linked instructor account is required.");
                }
            }
        }

                public Task<HashSet<int>> GetAuthorizedBookingIdsAsync()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.UserId <= 0 ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Invalid instructor session.");
            }

            int userId = instructor.UserId;
            int instructorId = instructor.InstructorId;

            return Task.Run(() =>
            {
                HashSet<int> bookingIds =
                    new HashSet<int>();

                using (var connection = db.GetConnection())
                {
                    connection.Open();

                    EnsureScheduleAuthorization(
                        connection,
                        instructor,
                        userId,
                        instructorId);

                    const string sql = @"
                        SELECT b.booking_id
                        FROM bookings b
                        INNER JOIN users u
                            ON u.instructor_id = b.instructor_id
                        INNER JOIN instructors i
                            ON i.instructor_id = b.instructor_id
                        WHERE b.instructor_id = @instructorId
                            AND u.user_id = @userId
                            AND u.role = 'Instructor'
                            AND u.status = 'Active'
                            AND i.status = 'Active'";

                    using (var command =
                        new MySqlCommand(sql, connection))
                    {
                        command.Parameters.AddWithValue(
                            "@userId", userId);

                        command.Parameters.AddWithValue(
                            "@instructorId", instructorId);

                        using (var reader =
                            command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                bookingIds.Add(
                                    reader.GetInt32("booking_id"));
                            }
                        }
                    }

                    EnsureScheduleAuthorization(
                        connection,
                        instructor,
                        userId,
                        instructorId);

                    if (!object.ReferenceEquals(
                            Session.CurrentUser, instructor) ||
                        instructor.UserId != userId ||
                        instructor.InstructorId != instructorId)
                    {
                        bookingIds.Clear();

                        throw new UnauthorizedAccessException(
                            "Instructor session has changed.");
                    }
                }

                return bookingIds;
            });
        }
        public Task<bool> HasAssignedScheduleChangedAsync(IEnumerable<Booking> cachedBookings)
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.UserId <= 0 ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Invalid instructor session.");
            }

            int userId = instructor.UserId;
            int instructorId = instructor.InstructorId;

            if (cachedBookings == null)
                throw new ArgumentNullException(nameof(cachedBookings));

            // Copy values before leaving the UI thread; the UI may clear its cache.
            var snapshot = new Dictionary<int, Booking>();
            foreach (Booking b in cachedBookings)
            {
                if (b.InstructorId != instructorId)
                    throw new UnauthorizedAccessException("Invalid cached assignment.");

                snapshot.Add(b.BookingId, new Booking
                {
                    EnrollmentId = b.EnrollmentId,
                    InstructorId = b.InstructorId,
                    VehicleId = b.VehicleId,
                    LessonType = b.LessonType,
                    BookingDate = b.BookingDate,
                    StartTime = b.StartTime,
                    EndTime = b.EndTime,
                    Status = b.Status,
                    StudentName = b.StudentName,
                    InstructorName = b.InstructorName,
                    RegistrationNumber = b.RegistrationNumber
                });
            }

            return Task.Run(() =>
            {
                var seen = new HashSet<int>();
                bool changed = false;

                using (var connection = db.GetConnection())
                {
                    connection.Open();

                    EnsureScheduleAuthorization(
                        connection,
                        instructor,
                        userId,
                        instructorId);

                    const string sql = @"
                        SELECT b.booking_id, b.enrollment_id, b.instructor_id,
                               b.vehicle_id, b.lesson_type, b.booking_date,
                               b.start_time, b.end_time, b.status,
                               s.full_name AS student_name,
                               i.full_name AS instructor_name,
                               v.registration_number
                        FROM bookings b
                        INNER JOIN enrollments e ON e.enrollment_id = b.enrollment_id
                        INNER JOIN students s ON s.student_id = e.student_id
                        LEFT JOIN vehicles v ON v.vehicle_id = b.vehicle_id
                        INNER JOIN users u
                            ON u.instructor_id = b.instructor_id
                        INNER JOIN instructors i
                            ON i.instructor_id = b.instructor_id
                        WHERE b.instructor_id = @instructorId
                            AND u.user_id = @userId
                            AND u.role = 'Instructor'
                            AND u.status = 'Active'
                            AND i.status = 'Active'";

                    using (var command =
                        new MySqlCommand(sql, connection))
                    {
                        command.Parameters.AddWithValue(
                            "@userId", userId);

                        command.Parameters.AddWithValue(
                            "@instructorId", instructorId);

                        using (var reader =
                            command.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                int id = reader.GetInt32("booking_id");
                                Booking cached;
                                if (!seen.Add(id) ||
                                    !snapshot.TryGetValue(id, out cached))
                                {
                                    changed = true;
                                    continue;
                                }

                                int? vehicleId = reader["vehicle_id"] == DBNull.Value
                                    ? (int?)null : reader.GetInt32("vehicle_id");
                                string registration = reader["registration_number"] == DBNull.Value
                                    ? null : reader.GetString("registration_number");

                                if (cached.EnrollmentId != reader.GetInt32("enrollment_id") ||
                                    cached.InstructorId != reader.GetInt32("instructor_id") ||
                                    cached.VehicleId != vehicleId ||
                                    cached.LessonType != reader.GetString("lesson_type") ||
                                    cached.BookingDate != reader.GetDateTime("booking_date") ||
                                    cached.StartTime != (TimeSpan)reader["start_time"] ||
                                    cached.EndTime != (TimeSpan)reader["end_time"] ||
                                    cached.Status != reader.GetString("status") ||
                                    cached.StudentName != reader.GetString("student_name") ||
                                    cached.InstructorName != reader.GetString("instructor_name") ||
                                    cached.RegistrationNumber != registration)
                                {
                                    changed = true;
                                }
                            }
                        }
                    }

                    EnsureScheduleAuthorization(
                        connection,
                        instructor,
                        userId,
                        instructorId);

                    if (!object.ReferenceEquals(
                            Session.CurrentUser, instructor) ||
                        instructor.UserId != userId ||
                        instructor.InstructorId != instructorId)
                    {
                        snapshot.Clear();

                        throw new UnauthorizedAccessException(
                            "Instructor session has changed.");
                    }
                }

                return changed || seen.Count != snapshot.Count;
            });
        }

        public Task<List<Booking>> GetMyAssignedBookingsAsync()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.UserId <= 0 ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Invalid instructor session.");
            }

            int userId = instructor.UserId;
            int instructorId = instructor.InstructorId;

            return Task.Run(() =>
            {
                if (!object.ReferenceEquals(
                        Session.CurrentUser, instructor) ||
                    instructor.UserId != userId ||
                    instructor.InstructorId != instructorId)
                {
                    throw new UnauthorizedAccessException(
                        "Instructor session has changed.");
                }

                List<Booking> result =
                    GetMyAssignedBookings();

                if (!object.ReferenceEquals(
                        Session.CurrentUser, instructor) ||
                    instructor.UserId != userId ||
                    instructor.InstructorId != instructorId)
                {
                    result.Clear();

                    throw new UnauthorizedAccessException(
                        "Instructor session has changed.");
                }

                return result;
            });
        }


        public DateTime GetSriLankaDatabaseTime()
        {
            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
                    SELECT DATE_ADD(
                        UTC_TIMESTAMP(),
                        INTERVAL 330 MINUTE
                    )";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    return Convert.ToDateTime(
                        command.ExecuteScalar());
                }
            }
        }

        public Task<DateTime> GetSriLankaDatabaseTimeAsync()
        {
            return Task.Run(() => GetSriLankaDatabaseTime());
        }

        public List<Booking> GetMyAssignedBookings()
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

            List<Booking> bookings =
                new List<Booking>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                EnsureScheduleAuthorization(
                    connection,
                    instructor,
                    userId,
                    instructorId);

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

                    INNER JOIN users u
                        ON u.instructor_id = i.instructor_id

                    LEFT JOIN vehicles v
                        ON b.vehicle_id = v.vehicle_id

                    WHERE b.instructor_id = @instructorId
                        AND u.user_id = @userId
                        AND u.role = 'Instructor'
                        AND u.status = 'Active'
                        AND i.status = 'Active'

                    ORDER BY
                        b.booking_date ASC,
                        b.start_time ASC,
                        b.booking_id ASC";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId", userId);

                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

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

                const string assignmentSql = @"
                    SELECT booking_id
                    FROM bookings
                    WHERE instructor_id = @instructorId";

                HashSet<int> authorizedBookingIds =
                    new HashSet<int>();

                using (var command =
                    new MySqlCommand(
                        assignmentSql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@instructorId", instructorId);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            authorizedBookingIds.Add(
                                reader.GetInt32("booking_id"));
                        }
                    }
                }

                foreach (Booking booking in bookings)
                {
                    if (!authorizedBookingIds.Contains(
                        booking.BookingId))
                    {
                        throw new UnauthorizedAccessException(
                            "Booking assignment permissions have changed.");
                    }
                }

                EnsureScheduleAuthorization(
                    connection,
                    instructor,
                    userId,
                    instructorId);

                if (!object.ReferenceEquals(
                        Session.CurrentUser, instructor) ||
                    instructor.UserId != userId ||
                    instructor.InstructorId != instructorId)
                {
                    throw new UnauthorizedAccessException(
                        "Instructor session has changed.");
                }
            }

            return bookings;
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

        public void UpdateAttendance(
            int bookingId,
            string status,
            string skillRating,
            string feedback)
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role = Session.CurrentUser.GetRole();

            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (role != "Receptionist" &&
                role != "Instructor")
            {
                throw new UnauthorizedAccessException(
                    "You do not have permission to update attendance.");
            }

            if (role == "Instructor" &&
                (instructor == null ||
                 instructor.InstructorId <= 0))
            {
                throw new UnauthorizedAccessException(
                    "Invalid instructor session.");
            }

            if (bookingId <= 0)
            {
                throw new ArgumentException(
                    "Invalid booking ID.");
            }

            if (status != "Completed" && status != "Absent")
            {
                throw new ArgumentException(
                    "Attendance status must be Completed or Absent.");
            }

            if (status == "Completed")
            {
                if (skillRating != "Excellent" &&
                    skillRating != "Good" &&
                    skillRating != "Needs Improvement")
                {
                    throw new ArgumentException(
                        "A valid skill rating is required.");
                }
            }
            else
            {
                skillRating = null;
                feedback = null;
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                using (var transaction = connection.BeginTransaction())
                {
                    try
                    {
                        int assignedInstructorId;
                        string currentStatus;
                        DateTime bookingDate;
                        TimeSpan endTime;

                        const string selectSql = @"
                    SELECT instructor_id, status,
                           booking_date, end_time
                    FROM bookings
                    WHERE booking_id = @bookingId
                    FOR UPDATE";

                        using (var command =
                            new MySqlCommand(
                                selectSql, connection, transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@bookingId", bookingId);

                            using (var reader = command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new InvalidOperationException(
                                        "Booking not found.");
                                }

                                assignedInstructorId =
                                    reader.GetInt32("instructor_id");

                                currentStatus =
                                    reader.GetString("status");

                                bookingDate =
                                    reader.GetDateTime("booking_date");

                                endTime =
                                    (TimeSpan)reader["end_time"];
                            }
                        }

                        if (role == "Instructor" &&
                            instructor.InstructorId !=
                            assignedInstructorId)
                        {
                            throw new UnauthorizedAccessException(
                                "You can only update your assigned bookings.");
                        }

                        if (currentStatus != "Scheduled")
                        {
                            throw new InvalidOperationException(
                                "Attendance can only be updated for scheduled bookings.");
                        }

                        DateTime databaseNow;

                        const string timeSql = @"
                    SELECT DATE_ADD(
                        UTC_TIMESTAMP(),
                        INTERVAL 330 MINUTE
                    )";

                        using (var command =
                            new MySqlCommand(
                                timeSql, connection, transaction))
                        {
                            databaseNow = Convert.ToDateTime(
                                command.ExecuteScalar());
                        }

                        DateTime lessonEnd =
                            bookingDate.Date.Add(endTime);

                        if (lessonEnd > databaseNow)
                        {
                            throw new InvalidOperationException(
                                "Attendance cannot be updated before the lesson ends.");
                        }

                        const string updateSql = @"
                    UPDATE bookings
                    SET status = @status,
                        skill_rating = @skillRating,
                        feedback = @feedback
                    WHERE booking_id = @bookingId
                    AND status = 'Scheduled'";

                        using (var command =
                            new MySqlCommand(
                                updateSql, connection, transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@status", status);

                            command.Parameters.AddWithValue(
                                "@skillRating",
                                (object)skillRating ?? DBNull.Value);

                            command.Parameters.AddWithValue(
                                "@feedback",
                                (object)feedback ?? DBNull.Value);

                            command.Parameters.AddWithValue(
                                "@bookingId", bookingId);

                            int affectedRows = command.ExecuteNonQuery();

                            if (affectedRows != 1)
                            {
                                throw new InvalidOperationException(
                                    "Attendance update failed. Please refresh and try again.");
                            }
                        }

                        transaction.Commit();
                    }
                    catch
                    {
                        transaction.Rollback();
                        throw;
                    }
                }
            }
        }




    }

}