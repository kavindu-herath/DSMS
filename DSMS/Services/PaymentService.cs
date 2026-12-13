using System;
using System.Collections.Generic;
using System.Data;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class PaymentService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        private const int MaxReferenceLength = 100;

        // Service-level role permissions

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
                    "You do not have permission to manage payments.");
            }
        }

        // Load actual payment records

        public List<Payment> GetAllPayments()
        {
            EnsurePermission();

            List<Payment> payments =
                new List<Payment>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string sql = @"
                    SELECT
                        py.payment_id,
                        py.enrollment_id,
                        py.amount,
                        py.payment_method,
                        py.reference_number,
                        py.payment_date,
                        py.received_by_user_id,
                        s.full_name AS student_name,
                        s.nic AS student_nic,
                        p.package_name,
                        u.full_name AS received_by_name
                    FROM payments py
                    INNER JOIN enrollments e
                        ON py.enrollment_id = e.enrollment_id
                    INNER JOIN students s
                        ON e.student_id = s.student_id
                    INNER JOIN packages p
                        ON e.package_id = p.package_id
                    INNER JOIN users u
                        ON py.received_by_user_id = u.user_id
                    ORDER BY py.payment_id DESC";

                using (var command =
                    new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        payments.Add(new Payment
                        {
                            PaymentId =
                                reader.GetInt32("payment_id"),

                            EnrollmentId =
                                reader.GetInt32("enrollment_id"),

                            Amount =
                                reader.GetDecimal("amount"),

                            PaymentMethod =
                                reader.GetString("payment_method"),

                            ReferenceNumber =
                                reader.IsDBNull(
                                    reader.GetOrdinal("reference_number"))
                                ? string.Empty
                                : reader.GetString("reference_number"),

                            PaymentDate =
                                reader.GetDateTime("payment_date"),

                            ReceivedByUserId =
                                reader.GetInt32("received_by_user_id"),

                            StudentName =
                                reader.GetString("student_name"),

                            StudentNIC =
                                reader.GetString("student_nic"),

                            PackageName =
                                reader.GetString("package_name"),

                            ReceivedByName =
                                reader.GetString("received_by_name")
                        });
                    }
                }
            }

            return payments;
        }

        // Validate payment inputs

        private void ValidatePayment(Payment payment)
        {
            if (payment == null)
            {
                throw new ArgumentException(
                    "Payment details are required.");
            }

            if (payment.EnrollmentId <= 0)
            {
                throw new ArgumentException(
                    "Please select a valid enrollment.");
            }

            if (payment.Amount <= 0m ||
                payment.Amount > 99999999.99m ||
                Math.Round(payment.Amount, 2) != payment.Amount)
            {
                throw new ArgumentException(
                    "Enter a valid payment amount.");
            }

            if (payment.PaymentMethod != "Cash" &&
                payment.PaymentMethod != "Card" &&
                payment.PaymentMethod != "Bank Transfer")
            {
                throw new ArgumentException(
                    "Select a valid payment method.");
            }

            string reference =
                (payment.ReferenceNumber ?? string.Empty).Trim();

            if (reference.Length > MaxReferenceLength)
            {
                throw new ArgumentException(
                    "Reference number cannot exceed 100 characters.");
            }

            if (payment.PaymentMethod != "Cash" &&
                string.IsNullOrWhiteSpace(reference))
            {
                throw new ArgumentException(
                    "Transaction reference number is required.");
            }

            if (payment.PaymentDate.Year < 1000 ||
                payment.PaymentDate.Date > DateTime.Today)
            {
                throw new ArgumentException(
                    "Select a valid payment date.");
            }
        }

        // Register a new payment

        public int RegisterPayment(Payment payment)
        {
            EnsurePermission();
            ValidatePayment(payment);

            int receivedByUserId =
                Session.CurrentUser.UserId;

            using (var connection = db.GetConnection())
            {
                connection.Open();

                using (var transaction =
                    connection.BeginTransaction(
                        IsolationLevel.ReadCommitted))
                {
                    try
                    {
                        // Validate receiving staff member

                        const string userSql = @"
                            SELECT role, status
                            FROM users
                            WHERE user_id = @userId
                            FOR UPDATE";

                        using (var command =
                            new MySqlCommand(
                                userSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@userId",
                                receivedByUserId);

                            using (var reader =
                                command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new UnauthorizedAccessException(
                                        "Invalid receiving user.");
                                }

                                string role =
                                    reader.GetString("role");

                                if (reader.GetString("status") != "Active" ||
                                    (role != "Admin" &&
                                     role != "Receptionist"))
                                {
                                    throw new UnauthorizedAccessException(
                                        "Access denied.");
                                }
                            }
                        }

                        // Validate and lock enrollment

                        decimal finalFee;
                        DateTime enrollmentDate;
                        int studentId;
                        string enrollmentStatus;

                        const string enrollmentSql = @"
                            SELECT
                                student_id,
                                final_fee,
                                enrollment_date,
                                status
                            FROM enrollments
                            WHERE enrollment_id = @enrollmentId
                            FOR UPDATE";

                        using (var command =
                            new MySqlCommand(
                                enrollmentSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@enrollmentId",
                                payment.EnrollmentId);

                            using (var reader =
                                command.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new InvalidOperationException(
                                        "Enrollment was not found.");
                                }

                                studentId =
                                    reader.GetInt32("student_id");

                                finalFee =
                                    reader.GetDecimal("final_fee");

                                enrollmentDate =
                                    reader.GetDateTime(
                                        "enrollment_date").Date;

                                enrollmentStatus =
                                    reader.GetString("status");
                            }
                        }

                        if (enrollmentStatus != "Active" &&
                            enrollmentStatus != "Completed")
                        {
                            throw new InvalidOperationException(
                                "This enrollment is not eligible for payments.");
                        }

                        // Validate actual student status

                        const string studentSql = @"
                            SELECT status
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
                                studentId);

                            object status =
                                command.ExecuteScalar();

                            if (status == null ||
                                Convert.ToString(status) != "Active")
                            {
                                throw new InvalidOperationException(
                                    "The selected student is not active.");
                            }
                        }

                        if (payment.PaymentDate.Date <
                            enrollmentDate)
                        {
                            throw new ArgumentException(
                                "Payment date cannot be earlier than the enrollment date.");
                        }

                        // Calculate actual total payments

                        decimal totalPaid;

                        const string balanceSql = @"
                            SELECT COALESCE(SUM(amount), 0)
                            FROM payments
                            WHERE enrollment_id = @enrollmentId";

                        using (var command =
                            new MySqlCommand(
                                balanceSql,
                                connection,
                                transaction))
                        {
                            command.Parameters.AddWithValue(
                                "@enrollmentId",
                                payment.EnrollmentId);

                            totalPaid = Convert.ToDecimal(
                                command.ExecuteScalar());
                        }

                        decimal outstanding =
                            finalFee - totalPaid;

                        if (outstanding <= 0m)
                        {
                            throw new InvalidOperationException(
                                "This enrollment is fully paid.");
                        }

                        if (payment.Amount > outstanding)
                        {
                            throw new InvalidOperationException(
                                "Payment exceeds the outstanding balance.");
                        }

                        // Insert payment record

                        const string insertSql = @"
                            INSERT INTO payments
                            (
                                enrollment_id,
                                amount,
                                payment_method,
                                reference_number,
                                payment_date,
                                received_by_user_id
                            )
                            VALUES
                            (
                                @enrollmentId,
                                @amount,
                                @method,
                                @reference,
                                @paymentDate,
                                @receivedBy
                            )";

                        int paymentId;

                        using (var command =
                            new MySqlCommand(
                                insertSql,
                                connection,
                                transaction))
                        {
                            string reference =
                                (payment.ReferenceNumber ??
                                 string.Empty).Trim();

                            command.Parameters.AddWithValue(
                                "@enrollmentId",
                                payment.EnrollmentId);

                            command.Parameters.AddWithValue(
                                "@amount",
                                payment.Amount);

                            command.Parameters.AddWithValue(
                                "@method",
                                payment.PaymentMethod);

                            command.Parameters.AddWithValue(
                                "@reference",
                                string.IsNullOrWhiteSpace(reference)
                                    ? (object)DBNull.Value
                                    : reference);

                            command.Parameters.AddWithValue(
                                "@paymentDate",
                                payment.PaymentDate.Date);

                            command.Parameters.AddWithValue(
                                "@receivedBy",
                                receivedByUserId);

                            command.ExecuteNonQuery();

                            paymentId = checked(
                                (int)command.LastInsertedId);
                        }

                        transaction.Commit();

                        payment.PaymentId = paymentId;

                        payment.ReceivedByUserId =
                            receivedByUserId;

                        return paymentId;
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
    }
}