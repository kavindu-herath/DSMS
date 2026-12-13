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
    }
}