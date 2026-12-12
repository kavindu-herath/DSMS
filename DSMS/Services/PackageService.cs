using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class PackageService
    {
        private readonly DatabaseConnection db = new DatabaseConnection();

        private void EnsureViewPermission()
        {
            if (Session.CurrentUser == null)
                throw new UnauthorizedAccessException("Please log in first.");
            string role = Session.CurrentUser.GetRole();
            if (role != "Admin" && role != "Receptionist")
                throw new UnauthorizedAccessException("You do not have permission to view packages.");
        }

        private void EnsureAdmin()
        {
            if (Session.CurrentUser == null || Session.CurrentUser.GetRole() != "Admin")
                throw new UnauthorizedAccessException("Only administrators can manage packages.");
        }

        public List<Package> GetAllPackages()
        {
            EnsureViewPermission();
            var packages = new List<Package>();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                const string sql = @"SELECT package_id, package_name, vehicle_category,
                    transmission, package_fee, theory_lessons, practical_lessons, description, status
                    FROM packages ORDER BY package_id DESC";
                using (var command = new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        packages.Add(new Package
                        {
                            PackageId = reader.GetInt32("package_id"),
                            PackageName = reader.GetString("package_name"),
                            VehicleCategory = reader.GetString("vehicle_category"),
                            Transmission = reader.GetString("transmission"),
                            PackageFee = reader.GetDecimal("package_fee"),
                            TheoryLessons = reader.GetInt32("theory_lessons"),
                            PracticalLessons = reader.GetInt32("practical_lessons"),
                            Description = Convert.ToString(reader["description"]),
                            Status = reader.GetString("status")
                        });
                    }
                }
            }
            return packages;
        }

        private void ValidatePackage(Package package)
        {
            if (package == null) throw new ArgumentException("Package details are required.");
            package.PackageName = (package.PackageName ?? "").Trim();
            package.VehicleCategory = (package.VehicleCategory ?? "").Trim().ToUpperInvariant();
            package.Description = (package.Description ?? "").Trim();
            if (package.PackageName.Length == 0 || package.PackageName.Length > 150)
                throw new ArgumentException("Enter a package name (1–150 characters).");
            if (package.VehicleCategory.Length == 0 || package.VehicleCategory.Length > 30)
                throw new ArgumentException("Enter a valid vehicle category (1–30 characters).");
            if (package.Transmission != "Manual" && package.Transmission != "Automatic")
                throw new ArgumentException("Select a valid transmission.");
            if (package.PackageFee <= 0m || package.PackageFee > 99999999.99m || decimal.Round(package.PackageFee, 2) != package.PackageFee)
                throw new ArgumentException("Enter a valid positive fee with up to two decimal places.");
            if (package.TheoryLessons < 0 || package.PracticalLessons < 0)
                throw new ArgumentException("Lesson counts must be non-negative whole numbers.");
            if (package.Description.Length > 255)
                throw new ArgumentException("Description must be at most 255 characters.");
        }

        private void AddPackageParameters(MySqlCommand command, Package package)
        {
            command.Parameters.AddWithValue("@name", package.PackageName);
            command.Parameters.AddWithValue("@category", package.VehicleCategory);
            command.Parameters.AddWithValue("@transmission", package.Transmission);
            command.Parameters.AddWithValue("@fee", package.PackageFee);
            command.Parameters.AddWithValue("@theory", package.TheoryLessons);
            command.Parameters.AddWithValue("@practical", package.PracticalLessons);
            command.Parameters.AddWithValue("@description", string.IsNullOrEmpty(package.Description) ? (object)DBNull.Value : package.Description);
        }

        public void RegisterPackage(Package package)
        {
            EnsureAdmin();
            ValidatePackage(package);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                const string sql = @"INSERT INTO packages
                    (package_name, vehicle_category, transmission, package_fee, theory_lessons,
                     practical_lessons, description, status)
                    VALUES (@name, @category, @transmission, @fee, @theory, @practical, @description, 'Active')";
                using (var command = new MySqlCommand(sql, connection))
                {
                    AddPackageParameters(command, package);
                    command.ExecuteNonQuery();
                }
            }
        }

        public void UpdatePackage(Package package)
        {
            EnsureAdmin();
            ValidatePackage(package);
            if (package.PackageId <= 0) throw new ArgumentException("Select a valid package.");
            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    // Lock the existing row. Editing does not change its status.
                    using (var check = new MySqlCommand("SELECT package_id FROM packages WHERE package_id=@id FOR UPDATE", connection, transaction))
                    {
                        check.Parameters.AddWithValue("@id", package.PackageId);
                        if (check.ExecuteScalar() == null)
                            throw new InvalidOperationException("Package no longer exists. Refresh and try again.");
                    }
                    const string sql = @"UPDATE packages SET package_name=@name,
                        vehicle_category=@category, transmission=@transmission, package_fee=@fee,
                        theory_lessons=@theory, practical_lessons=@practical, description=@description
                        WHERE package_id=@id";
                    using (var command = new MySqlCommand(sql, connection, transaction))
                    {
                        AddPackageParameters(command, package);
                        command.Parameters.AddWithValue("@id", package.PackageId);
                        command.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }
            }
        }

        public void ChangePackageStatus(int packageId, string expectedStatus, string newStatus)
        {
            EnsureAdmin();
            if (packageId <= 0 ||
                (expectedStatus != "Active" && expectedStatus != "Inactive") ||
                (newStatus != "Active" && newStatus != "Inactive") || expectedStatus == newStatus)
                throw new ArgumentException("Invalid package status change.");
            using (var connection = db.GetConnection())
            {
                connection.Open();
                const string sql = "UPDATE packages SET status=@newStatus WHERE package_id=@id AND status=@expectedStatus";
                using (var command = new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@newStatus", newStatus);
                    command.Parameters.AddWithValue("@id", packageId);
                    command.Parameters.AddWithValue("@expectedStatus", expectedStatus);
                    if (command.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Package status has changed. Refresh and try again.");
                }
            }
        }
    }
}
