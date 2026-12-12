
using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class EnrollmentService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        // Role permissions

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
                    "You do not have permission to manage enrollments.");
            }
        }

        // Load all enrollments

        public List<Enrollment> GetAllEnrollments()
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
                    ORDER BY e.enrollment_id DESC";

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

        // Final course fee calculation

        private decimal CalculateFinalFee(
            decimal courseFee,
            decimal discountPercent)
        {
            return Math.Round(
                courseFee *
                (1m - discountPercent / 100m),
                2,
                MidpointRounding.AwayFromZero);
        }

        // Validate enrollment inputs

        private void ValidateEnrollment(
            Enrollment enrollment)
        {
            if (enrollment == null)
            {
                throw new ArgumentException(
                    "Enrollment details are required.");
            }

            if (enrollment.StudentId <= 0)
            {
                throw new ArgumentException(
                    "Please select a valid student.");
            }

            if (enrollment.PackageId <= 0)
            {
                throw new ArgumentException(
                    "Please select a valid course package.");
            }

            if (enrollment.DiscountPercent < 0m ||
                enrollment.DiscountPercent > 100m ||
                Math.Round(enrollment.DiscountPercent, 2)
                    != enrollment.DiscountPercent)
            {
                throw new ArgumentException(
                    "Enter a valid discount percentage from 0 to 100.");
            }

            if (enrollment.EnrollmentDate == DateTime.MinValue ||
                enrollment.EnrollmentDate.Date > DateTime.Today ||
                enrollment.EnrollmentDate.Year < 1000)
            {
                throw new ArgumentException(
                    "Please select a valid enrollment date.");
            }
        }

        // Register enrollment

        public void RegisterEnrollment(
            Enrollment enrollment)
        {
            EnsurePermission();
            ValidateEnrollment(enrollment);

            using (var connection = db.GetConnection())
            {
                connection.Open();

                using (var transaction =
                    connection.BeginTransaction())
                {
                    try
                    {
                        // Validate and lock student

                        const string studentSql = @"
                                SELECT status, registration_date
                                FROM students
                                WHERE student_id = @studentId
                                FOR UPDATE";

                        using (var command =
                            new MySqlCommand(
                                studentSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@studentId",
                                enrollment.StudentId);

                            using (var reader = command.ExecuteReader())
                        {
                    if (!reader.Read() ||
                        reader.GetString("status") != "Active")
                    {
                        throw new InvalidOperationException(
                            "The selected student is not active.");
                    }

                    DateTime registrationDate =
                        reader.GetDateTime("registration_date").Date;

                    if (enrollment.EnrollmentDate.Date <
                        registrationDate)
                    {
                        throw new ArgumentException(
                            "Enrollment date cannot be earlier than the student's registration date.");
                    }
                }
                        }

                        // Load and lock current package details

                        const string packageSql = @"
                            SELECT
                                package_fee,
                                theory_lessons,
                                practical_lessons,
                                vehicle_category,
                                transmission,
                                status
                            FROM packages
                            WHERE package_id = @packageId
                            FOR UPDATE";

                        using (var command =
                            new MySqlCommand(
                                packageSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@packageId",
                                enrollment.PackageId);

                            using (var reader =
                                command.ExecuteReader())
                            {
                                if (!reader.Read() ||
                                    reader.GetString("status")
                                        != "Active")
                                {
                                    throw new InvalidOperationException(
                                        "The selected package is not active.");
                                }

                                decimal currentFee =
                                    reader.GetDecimal("package_fee");

                                int currentTheory =
                                    reader.GetInt32("theory_lessons");

                                int currentPractical =
                                    reader.GetInt32("practical_lessons");

                                string currentCategory =
                                    reader.GetString("vehicle_category");

                                string currentTransmission =
                                    reader.GetString("transmission");

                                // Prevent saving outdated package terms

                                if (enrollment.CourseFee != currentFee ||
                                    enrollment.TheoryLessons != currentTheory ||
                                    enrollment.PracticalLessons != currentPractical ||
                                    enrollment.VehicleCategory != currentCategory ||
                                    enrollment.Transmission != currentTransmission)
                                {
                                    throw new InvalidOperationException(
                                        "Package details have changed. Refresh and select the package again.");
                                }

                                enrollment.CourseFee =
                                    currentFee;

                                enrollment.TheoryLessons =
                                    currentTheory;

                                enrollment.PracticalLessons =
                                    currentPractical;

                                enrollment.VehicleCategory =
                                    currentCategory;

                                enrollment.Transmission =
                                    currentTransmission;
                            }
                        }

                        // Prevent duplicate active enrollments

                        const string duplicateSql = @"
                            SELECT COUNT(*)
                            FROM enrollments
                            WHERE student_id = @studentId
                              AND package_id = @packageId
                              AND status = 'Active'";

                        using (var command =
                            new MySqlCommand(
                                duplicateSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@studentId",
                                enrollment.StudentId);

                            command.Parameters.AddWithValue(
                                "@packageId",
                                enrollment.PackageId);

                            int count = Convert.ToInt32(
                                command.ExecuteScalar());

                            if (count > 0)
                            {
                                throw new InvalidOperationException(
                                    "This student already has an active enrollment for this course package.");
                            }
                        }

                        // Calculate final fee using validated values

                        enrollment.FinalFee =
                            CalculateFinalFee(
                                enrollment.CourseFee,
                                enrollment.DiscountPercent);

                        // Insert enrollment

                        const string insertSql = @"
                            INSERT INTO enrollments
                            (
                                student_id,
                                package_id,
                                course_fee,
                                discount_percent,
                                final_fee,
                                theory_lessons,
                                practical_lessons,
                                vehicle_category,
                                transmission,
                                enrollment_date,
                                status
                            )
                            VALUES
                            (
                                @studentId,
                                @packageId,
                                @courseFee,
                                @discount,
                                @finalFee,
                                @theory,
                                @practical,
                                @category,
                                @transmission,
                                @date,
                                'Active'
                            )";

                        int newId;

                        using (var command =
                            new MySqlCommand(
                                insertSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@studentId",
                                enrollment.StudentId);

                            command.Parameters.AddWithValue(
                                "@packageId",
                                enrollment.PackageId);

                            command.Parameters.AddWithValue(
                                "@courseFee",
                                enrollment.CourseFee);

                            command.Parameters.AddWithValue(
                                "@discount",
                                enrollment.DiscountPercent);

                            command.Parameters.AddWithValue(
                                "@finalFee",
                                enrollment.FinalFee);

                            command.Parameters.AddWithValue(
                                "@theory",
                                enrollment.TheoryLessons);

                            command.Parameters.AddWithValue(
                                "@practical",
                                enrollment.PracticalLessons);

                            command.Parameters.AddWithValue(
                                "@category",
                                enrollment.VehicleCategory);

                            command.Parameters.AddWithValue(
                                "@transmission",
                                enrollment.Transmission);

                            command.Parameters.AddWithValue(
                                "@date",
                                enrollment.EnrollmentDate.Date);

                            command.ExecuteNonQuery();

                            newId = checked(
                                (int)command.LastInsertedId);
                        }

                        transaction.Commit();

                        enrollment.EnrollmentId = newId;
                        enrollment.Status = "Active";
                    }
                    catch (MySqlException ex)
                        when (ex.Number == 1062)
                    {
                        throw new InvalidOperationException(
                            "This student already has an active enrollment for this course package.",
                            ex);
                    }
                }
            }
        }

        // Change enrollment status

        public void ChangeEnrollmentStatus(
            int enrollmentId,
            string expectedStatus,
            string newStatus)
        {
            EnsurePermission();

            if (enrollmentId <= 0)
            {
                throw new ArgumentException(
                    "Please select a valid enrollment.");
            }

            if (expectedStatus != "Active" ||
                (newStatus != "Completed" &&
                 newStatus != "Cancelled"))
            {
                throw new ArgumentException(
                    "Invalid enrollment status change.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
                    UPDATE enrollments
                    SET status = @newStatus
                    WHERE enrollment_id = @id
                      AND status = @expectedStatus";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@newStatus", newStatus);

                    command.Parameters.AddWithValue(
                        "@id", enrollmentId);

                    command.Parameters.AddWithValue(
                        "@expectedStatus", expectedStatus);

                    int affectedRows =
                        command.ExecuteNonQuery();

                    if (affectedRows != 1)
                    {
                        throw new InvalidOperationException(
                            "Enrollment status has changed. Refresh and try again.");
                    }
                }
            }
        }
    }
}
