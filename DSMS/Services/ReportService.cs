using System;
using System.Data;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    // Read-only reports. Admin only, as in the existing navigation permissions.
    public sealed class ReportService
    {
        private readonly DatabaseConnection db = new DatabaseConnection();
        private const int MaxRows = 5000;
        private const string Access = "EXISTS (SELECT 1 FROM users u WHERE u.user_id = @userId AND u.role = 'Admin' AND u.status = 'Active')";

        public static ReportOption[] GetOptions()
        {
            return new[]
            {
                new ReportOption(ReportKind.Students, "Student registrations", "Registration dates in range; status is current."),
                new ReportOption(ReportKind.Enrollments, "Course enrollments", "Enrollment dates in range; status and agreed fees are current."),
                new ReportOption(ReportKind.Instructors, "Instructor activity", "All instructor profiles; booking counts within range. Status is current."),
                new ReportOption(ReportKind.Vehicles, "Vehicle activity", "All vehicle profiles; booking counts within range. Status is current."),
                new ReportOption(ReportKind.Bookings, "Lesson bookings", "Booking dates in range; includes all statuses."),
                new ReportOption(ReportKind.Attendance, "Attendance", "Completed and Absent lessons only, by booking date."),
                new ReportOption(ReportKind.TrainingProgress, "Training progress", "Enrollment cohort in range; completed lessons up to end date. Current booking status, not an audit snapshot; zero total quota shows 0% (same as Training Progress)."),
                new ReportOption(ReportKind.Examinations, "Examination attempts", "Exam dates in range; includes all attempts and current results."),
                new ReportOption(ReportKind.ExamStatistics, "Pass / fail statistics", "By exam type and exam date; pass rate = Passed / (Passed + Failed). Absent excluded from rate."),
                new ReportOption(ReportKind.Payments, "Payment transactions", "Payment dates in range. Recorded receipts, not profit."),
                new ReportOption(ReportKind.DailyIncome, "Daily income", "Recorded payments grouped by payment date, LKR."),
                new ReportOption(ReportKind.WeeklyIncome, "Weekly income", "Recorded payments grouped by Monday-start week; only dates within range included."),
                new ReportOption(ReportKind.MonthlyIncome, "Monthly income", "Recorded payments grouped by calendar month; only dates within range included."),
                new ReportOption(ReportKind.Outstanding, "Outstanding balances", "Current positive balances using all recorded payments. With all dates and no search, Active subtotal matches Dashboard; active + completed matches Payment Management. Inactive students are included in balances but cannot receive payments. Cancelled excluded. Uncheck All enrollment dates to restrict the enrollment cohort (not a historical balance).")
            };
        }

        private static User RequireAdmin()
        {
            User user = Session.CurrentUser;
            if (user == null || user.UserId <= 0 || user.GetRole() != "Admin")
                throw new UnauthorizedAccessException("Reports require an active Admin account.");
            return user;
        }

        private static void VerifySession(User user)
        {
            if (!object.ReferenceEquals(Session.CurrentUser, user) || user.GetRole() != "Admin")
                throw new UnauthorizedAccessException("Report session changed.");
        }

        private static void CheckAccount(MySqlConnection connection, User user)
        {
            VerifySession(user);
            using (var cmd = new MySqlCommand("SELECT " + Access, connection))
            {
                cmd.CommandTimeout = 15;
                cmd.Parameters.AddWithValue("@userId", user.UserId);
                if (Convert.ToInt32(cmd.ExecuteScalar()) != 1)
                    throw new UnauthorizedAccessException("Report access has been revoked.");
            }
            VerifySession(user);
        }

        public void EnsureAccess()
        {
            User user = RequireAdmin();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                CheckAccount(connection, user);
            }
        }

        private static DateTime ReadSchoolTime(MySqlConnection connection)
        {
            using (var cmd = new MySqlCommand("SELECT DATE_ADD(UTC_TIMESTAMP(6), INTERVAL 330 MINUTE)", connection))
            {
                cmd.CommandTimeout = 15;
                return DateTime.SpecifyKind(Convert.ToDateTime(cmd.ExecuteScalar()), DateTimeKind.Unspecified);
            }
        }

        public DateTime GetSchoolDate()
        {
            User user = RequireAdmin();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                CheckAccount(connection, user);
                DateTime today = ReadSchoolTime(connection).Date;
                CheckAccount(connection, user);
                return today;
            }
        }

        public ReportData Generate(ReportKind kind, DateTime from, DateTime to, bool allEnrollmentDates = false)
        {
            User user = RequireAdmin();
            from = from.Date; to = to.Date;
            if (allEnrollmentDates && kind != ReportKind.Outstanding)
                throw new ArgumentException("All enrollment dates is only available for outstanding balances.");
            if (from.Year < 1000 || to < from)
                throw new ArgumentException("Select a valid inclusive date range.");
            ReportOption option = Array.Find(GetOptions(), x => x.Kind == kind);
            if (option == null) throw new ArgumentException("Select a valid report.");
            string order;
            string query = Query(kind, out order);
            var rows = new DataTable();
            rows.Locale = System.Globalization.CultureInfo.InvariantCulture;
            using (var connection = db.GetConnection())
            {
                connection.Open();
                CheckAccount(connection, user);
                // The fixed query is one statement snapshot. No user input becomes SQL text.
                using (var cmd = new MySqlCommand("SELECT r.* FROM (" + query + ") r WHERE " + Access +
                    " ORDER BY " + order + " LIMIT 5001", connection))
                {
                    cmd.Parameters.AddWithValue("@userId", user.UserId);
                    cmd.Parameters.AddWithValue("@from", from);
                    cmd.Parameters.AddWithValue("@to", to);
                    if (kind == ReportKind.Outstanding)
                        cmd.Parameters.AddWithValue("@allBalances", allEnrollmentDates ? 1 : 0);
                    cmd.CommandTimeout = 30;
                    using (var reader = cmd.ExecuteReader()) rows.Load(reader);
                }
                DateTime generatedAt = ReadSchoolTime(connection);
                CheckAccount(connection, user);
                if (rows.Rows.Count > MaxRows)
                    throw new InvalidOperationException("More than 5,000 report rows. Narrow the date range or ask the administrator for a paginated report.");
                return new ReportData(option, from, to, generatedAt, rows, allEnrollmentDates);
            }
        }

        private static string Query(ReportKind kind, out string order)
        {
            switch (kind)
            {
                case ReportKind.Students:
                    order = "`Registered`, `Student ID`";
                    return @"SELECT s.student_id AS `Student ID`, s.full_name AS `Student`,
                        s.registration_date AS `Registered`, s.status AS `Status`
                        FROM students s WHERE s.registration_date BETWEEN @from AND @to";
                case ReportKind.Enrollments:
                    order = "`Enrolled`, `Enrollment ID`";
                    return @"SELECT e.enrollment_id AS `Enrollment ID`, s.full_name AS `Student`,
                        p.package_name AS `Package`, e.enrollment_date AS `Enrolled`,
                        e.final_fee AS `Agreed fee (LKR)`, e.status AS `Status`
                        FROM enrollments e JOIN students s ON s.student_id=e.student_id
                        JOIN packages p ON p.package_id=e.package_id
                        WHERE e.enrollment_date BETWEEN @from AND @to";
                case ReportKind.Instructors:
                    order = "`Instructor ID`";
                    return @"SELECT i.instructor_id AS `Instructor ID`, i.full_name AS `Instructor`,
                        i.vehicle_category AS `Category`, i.status AS `Status`, COUNT(b.booking_id) AS `Bookings`,
                        COUNT(CASE WHEN b.status='Completed' THEN 1 END) AS `Completed`,
                        COUNT(CASE WHEN b.status='Scheduled' THEN 1 END) AS `Scheduled`,
                        COUNT(CASE WHEN b.status='Absent' THEN 1 END) AS `Absent`,
                        COUNT(CASE WHEN b.status='Cancelled' THEN 1 END) AS `Cancelled`
                        FROM instructors i LEFT JOIN bookings b ON b.instructor_id=i.instructor_id
                        AND b.booking_date BETWEEN @from AND @to
                        GROUP BY i.instructor_id,i.full_name,i.vehicle_category,i.status";
                case ReportKind.Vehicles:
                    order = "`Vehicle ID`";
                    return @"SELECT v.vehicle_id AS `Vehicle ID`, v.registration_number AS `Registration`,
                        v.brand AS `Brand`, v.model AS `Model`, v.status AS `Status`,
                        COUNT(b.booking_id) AS `Bookings`,
                        COUNT(CASE WHEN b.status='Completed' THEN 1 END) AS `Completed`,
                        COUNT(CASE WHEN b.status='Scheduled' THEN 1 END) AS `Scheduled`,
                        COUNT(CASE WHEN b.status='Absent' THEN 1 END) AS `Absent`,
                        COUNT(CASE WHEN b.status='Cancelled' THEN 1 END) AS `Cancelled`
                        FROM vehicles v LEFT JOIN bookings b ON b.vehicle_id=v.vehicle_id
                        AND b.booking_date BETWEEN @from AND @to
                        GROUP BY v.vehicle_id,v.registration_number,v.brand,v.model,v.status";
                case ReportKind.Bookings:
                case ReportKind.Attendance:
                    order = "`Date`, `Start`, `Booking ID`";
                    return @"SELECT b.booking_id AS `Booking ID`, s.full_name AS `Student`,
                        i.full_name AS `Instructor`, b.lesson_type AS `Type`, b.booking_date AS `Date`,
                        b.start_time AS `Start`, b.end_time AS `End`, b.status AS `Status`
                        FROM bookings b JOIN enrollments e ON e.enrollment_id=b.enrollment_id
                        JOIN students s ON s.student_id=e.student_id JOIN instructors i ON i.instructor_id=b.instructor_id
                        WHERE b.booking_date BETWEEN @from AND @to" +
                        (kind == ReportKind.Attendance ? " AND b.status IN ('Completed','Absent')" : "");
                case ReportKind.TrainingProgress:
                    order = "`Enrollment ID`";
                    return @"SELECT e.enrollment_id AS `Enrollment ID`, s.full_name AS `Student`,
                        p.package_name AS `Package`, e.status AS `Status`,
                        e.theory_lessons AS `Theory required`, COALESCE(b.theory_done,0) AS `Theory completed`,
                        e.practical_lessons AS `Practical required`, COALESCE(b.practical_done,0) AS `Practical completed`,
                        CASE WHEN e.theory_lessons + e.practical_lessons = 0 THEN 0.00 ELSE
                        ROUND(100.0*(LEAST(e.theory_lessons,COALESCE(b.theory_done,0)) +
                        LEAST(e.practical_lessons,COALESCE(b.practical_done,0))) /
                        (e.theory_lessons + e.practical_lessons),2) END AS `Progress %`
                        FROM enrollments e JOIN students s ON s.student_id=e.student_id
                        JOIN packages p ON p.package_id=e.package_id
                        LEFT JOIN (SELECT enrollment_id,
                        COUNT(CASE WHEN lesson_type='Theory' THEN 1 END) AS theory_done,
                        COUNT(CASE WHEN lesson_type='Practical' THEN 1 END) AS practical_done
                        FROM bookings WHERE status='Completed' AND booking_date <= @to GROUP BY enrollment_id) b
                        ON b.enrollment_id=e.enrollment_id WHERE e.enrollment_date BETWEEN @from AND @to";
                case ReportKind.Examinations:
                    order = "`Exam date`, `Time`, `Exam ID`";
                    return @"SELECT x.examination_id AS `Exam ID`, s.full_name AS `Student`,
                        x.exam_type AS `Type`, x.exam_date AS `Exam date`, x.exam_time AS `Time`,
                        x.attempt_number AS `Attempt`, x.status AS `Status`
                        FROM examinations x JOIN enrollments e ON e.enrollment_id=x.enrollment_id
                        JOIN students s ON s.student_id=e.student_id WHERE x.exam_date BETWEEN @from AND @to";
                case ReportKind.ExamStatistics:
                    order = "`Type`";
                    return @"SELECT t.exam_type AS `Type`, COUNT(x.examination_id) AS `Attempts`,
                        COUNT(CASE WHEN x.status='Passed' THEN 1 END) AS `Passed`,
                        COUNT(CASE WHEN x.status='Failed' THEN 1 END) AS `Failed`,
                        COUNT(CASE WHEN x.status='Absent' THEN 1 END) AS `Absent`,
                        COUNT(CASE WHEN x.status='Scheduled' THEN 1 END) AS `Scheduled`,
                        COUNT(CASE WHEN x.status='Cancelled' THEN 1 END) AS `Cancelled`,
                        ROUND(100.0*COUNT(CASE WHEN x.status='Passed' THEN 1 END)/
                        NULLIF(COUNT(CASE WHEN x.status IN ('Passed','Failed') THEN 1 END),0),2) AS `Pass rate %`
                        FROM (SELECT 'Theory' AS exam_type UNION ALL SELECT 'Practical') t
                        LEFT JOIN examinations x ON x.exam_type=t.exam_type AND x.exam_date BETWEEN @from AND @to
                        GROUP BY t.exam_type";
                case ReportKind.Payments:
                    order = "`Payment date`, `Payment ID`";
                    return @"SELECT py.payment_id AS `Payment ID`, s.full_name AS `Student`,
                        e.enrollment_id AS `Enrollment ID`, py.payment_date AS `Payment date`,
                        py.payment_method AS `Method`, py.amount AS `Income (LKR)`
                        FROM payments py JOIN enrollments e ON e.enrollment_id=py.enrollment_id
                        JOIN students s ON s.student_id=e.student_id WHERE py.payment_date BETWEEN @from AND @to";
                case ReportKind.DailyIncome:
                case ReportKind.WeeklyIncome:
                case ReportKind.MonthlyIncome:
                    order = "`Period`";
                    string period = kind == ReportKind.DailyIncome ? "payment_date" :
                        kind == ReportKind.WeeklyIncome ? "DATE_SUB(payment_date, INTERVAL WEEKDAY(payment_date) DAY)" :
                        "DATE_FORMAT(payment_date, '%Y-%m-01')";
                    return "SELECT " + period + " AS `Period`, COUNT(*) AS `Payments`, SUM(amount) AS `Income (LKR)`" +
                        " FROM payments WHERE payment_date BETWEEN @from AND @to GROUP BY " + period;
                case ReportKind.Outstanding:
                    order = "`Enrollment status`, `Outstanding (LKR)` DESC, `Enrollment ID`";
                    return @"SELECT e.enrollment_id AS `Enrollment ID`, s.full_name AS `Student`,
                        p.package_name AS `Package`, e.final_fee AS `Agreed fee (LKR)`,
                        COALESCE(py.paid,0) AS `Paid (LKR)`, GREATEST(e.final_fee-COALESCE(py.paid,0),0) AS `Outstanding (LKR)`,
                        e.status AS `Enrollment status`, s.status AS `Student status`
                        FROM enrollments e JOIN students s ON s.student_id=e.student_id
                        JOIN packages p ON p.package_id=e.package_id
                        LEFT JOIN (SELECT enrollment_id,SUM(amount) AS paid FROM payments GROUP BY enrollment_id) py
                        ON py.enrollment_id=e.enrollment_id
                        WHERE e.status IN ('Active','Completed')
                        AND (@allBalances = 1 OR e.enrollment_date BETWEEN @from AND @to)
                        AND e.final_fee > COALESCE(py.paid,0)";
                default: throw new ArgumentException("Unknown report.");
            }
        }
    }
}
