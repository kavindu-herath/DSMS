using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class VehicleService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();


        // Check View Permission

        private void EnsureViewPermission()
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
                    "You do not have permission to view vehicles.");
            }
        }


        // Check Admin Permission

        private void EnsureAdmin()
        {
            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Only administrators can manage vehicles.");
            }
        }


        // Get All Vehicles

        public List<Vehicle> GetAllVehicles()
        {
            EnsureViewPermission();

            List<Vehicle> vehicles =
                new List<Vehicle>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        vehicle_id,
                        registration_number,
                        brand,
                        model,
                        vehicle_category,
                        transmission,
                        status
                    FROM vehicles
                    ORDER BY vehicle_id DESC";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            vehicles.Add(new Vehicle
                            {
                                VehicleId =
                                    reader.GetInt32("vehicle_id"),

                                RegistrationNumber =
                                    reader.GetString("registration_number"),

                                Brand =
                                    reader.GetString("brand"),

                                Model =
                                    reader.GetString("model"),

                                VehicleCategory =
                                    reader.GetString("vehicle_category"),

                                Transmission =
                                    reader.GetString("transmission"),

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return vehicles;
        }
                // Get vehicles assigned to the logged-in instructor
        public List<Vehicle> GetMyAssignedVehicles()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            if (instructor == null ||
                instructor.GetRole() != "Instructor" ||
                instructor.InstructorId <= 0)
            {
                throw new UnauthorizedAccessException(
                    "Only linked instructors can view assigned vehicles.");
            }

            List<Vehicle> vehicles =
                new List<Vehicle>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                const string authorizationSql = @"
    SELECT COUNT(*)
    FROM users u
    INNER JOIN instructors i
        ON i.instructor_id = u.instructor_id
    WHERE u.user_id = @userId
        AND u.instructor_id = @instructorId
        AND u.role = 'Instructor'
        AND u.status = 'Active'
        AND i.status = 'Active'";

using (var authorizationCommand =
    new MySqlCommand(authorizationSql, connection))
{
    authorizationCommand.Parameters.AddWithValue(
        "@userId", instructor.UserId);

    authorizationCommand.Parameters.AddWithValue(
        "@instructorId", instructor.InstructorId);

    if (Convert.ToInt32(
        authorizationCommand.ExecuteScalar()) != 1)
    {
        throw new UnauthorizedAccessException(
            "Access denied. An active linked instructor account is required.");
    }
}

                const string sql = @"
                    SELECT DISTINCT
                        v.vehicle_id,
                        v.registration_number,
                        v.brand,
                        v.model,
                        v.vehicle_category,
                        v.transmission,
                        v.status
                    FROM vehicles v

                    INNER JOIN bookings b
                        ON v.vehicle_id = b.vehicle_id

                    INNER JOIN users u
                        ON b.instructor_id = u.instructor_id

                    INNER JOIN instructors i
                        ON i.instructor_id = u.instructor_id

                    WHERE u.user_id = @userId
                        AND u.instructor_id = @instructorId
                        AND u.role = 'Instructor'
                        AND u.status = 'Active'
                        AND i.status = 'Active'
                        AND b.lesson_type = 'Practical'
                        AND b.status = 'Scheduled'
                    AND (
                    b.booking_date > CURRENT_DATE()
                    OR (
                        b.booking_date = CURRENT_DATE()
                        AND b.end_time > CURRENT_TIME()
                    )
                )
                    ORDER BY v.registration_number";

                using (var command =
                    new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue(
                        "@userId",
                        instructor.UserId);

                    command.Parameters.AddWithValue(
                        "@instructorId",
                        instructor.InstructorId);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            vehicles.Add(new Vehicle
                            {
                                VehicleId =
                                    reader.GetInt32("vehicle_id"),

                                RegistrationNumber =
                                    reader.GetString("registration_number"),

                                Brand =
                                    reader.GetString("brand"),

                                Model =
                                    reader.GetString("model"),

                                VehicleCategory =
                                    reader.GetString("vehicle_category"),

                                Transmission =
                                    reader.GetString("transmission"),

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return vehicles;
        }
        private void ValidateVehicle(Vehicle vehicle)
        {
            if (vehicle == null)
            {
                throw new ArgumentException(
                    "Vehicle details are required.");
            }

            vehicle.RegistrationNumber =
                (vehicle.RegistrationNumber ?? "")
                .Trim().ToUpperInvariant();

            vehicle.Brand =
                (vehicle.Brand ?? "").Trim();

            vehicle.Model =
                (vehicle.Model ?? "").Trim();

            vehicle.VehicleCategory =
                (vehicle.VehicleCategory ?? "")
                .Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(vehicle.RegistrationNumber) ||
                vehicle.RegistrationNumber.Length > 30)
            {
                throw new ArgumentException(
                    "Enter a valid registration number.");
            }

            if (string.IsNullOrWhiteSpace(vehicle.Brand) ||
                vehicle.Brand.Length > 80)
            {
                throw new ArgumentException(
                    "Enter a valid vehicle brand.");
            }

            if (string.IsNullOrWhiteSpace(vehicle.Model) ||
                vehicle.Model.Length > 80)
            {
                throw new ArgumentException(
                    "Enter a valid vehicle model.");
            }

            if (string.IsNullOrWhiteSpace(vehicle.VehicleCategory) ||
                vehicle.VehicleCategory.Length > 30)
            {
                throw new ArgumentException(
                    "Enter a valid vehicle category.");
            }

            if (vehicle.Transmission != "Manual" &&
                vehicle.Transmission != "Automatic")
            {
                throw new ArgumentException(
                    "Select a valid transmission.");
            }

            if (vehicle.Status != "Available" &&
                vehicle.Status != "Maintenance" &&
                vehicle.Status != "Inactive")
            {
                throw new ArgumentException(
                    "Select a valid vehicle status.");
            }
        }

        public void RegisterVehicle(Vehicle vehicle)
        {
            EnsureAdmin();

            ValidateVehicle(vehicle);

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            INSERT INTO vehicles
            (
                registration_number,
                brand,
                model,
                vehicle_category,
                transmission,
                status
            )
            VALUES
            (
                @registration,
                @brand,
                @model,
                @category,
                @transmission,
                @status
            )";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@registration",
                        vehicle.RegistrationNumber);

                    command.Parameters.AddWithValue(
                        "@brand",
                        vehicle.Brand);

                    command.Parameters.AddWithValue(
                        "@model",
                        vehicle.Model);

                    command.Parameters.AddWithValue(
                        "@category",
                        vehicle.VehicleCategory);

                    command.Parameters.AddWithValue(
                        "@transmission",
                        vehicle.Transmission);

                    command.Parameters.AddWithValue(
                        "@status",
                        vehicle.Status);

                    try
                    {
                        command.ExecuteNonQuery();
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                        {
                            throw new InvalidOperationException(
                                "This registration number already exists.");
                        }

                        throw;
                    }
                }
            }
        }

        public void UpdateVehicle(Vehicle vehicle)
        {
            EnsureAdmin();

            ValidateVehicle(vehicle);

            if (vehicle.VehicleId <= 0)
            {
                throw new ArgumentException(
                    "Invalid vehicle ID.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            UPDATE vehicles
            SET
                registration_number = @registration,
                brand = @brand,
                model = @model,
                vehicle_category = @category,
                transmission = @transmission
            WHERE vehicle_id = @id";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@registration", vehicle.RegistrationNumber);

                    command.Parameters.AddWithValue(
                        "@brand", vehicle.Brand);

                    command.Parameters.AddWithValue(
                        "@model", vehicle.Model);

                    command.Parameters.AddWithValue(
                        "@category", vehicle.VehicleCategory);

                    command.Parameters.AddWithValue(
                        "@transmission", vehicle.Transmission);

                    command.Parameters.AddWithValue(
                        "@id", vehicle.VehicleId);

                    try
                    {
                        int rows = command.ExecuteNonQuery();

                        if (rows == 0)
                        {
                            throw new InvalidOperationException(
                                "Vehicle not found or no changes were made.");
                        }
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                        {
                            throw new InvalidOperationException(
                                "This registration number already exists.");
                        }

                        throw;
                    }
                }
            }
        }
        public void ChangeVehicleStatus(
    int vehicleId,
    string expectedStatus,
    string newStatus)
        {
            EnsureAdmin();

            if (vehicleId <= 0)
            {
                throw new ArgumentException(
                    "Invalid vehicle ID.");
            }

            if (newStatus != "Available" &&
                newStatus != "Maintenance" &&
                newStatus != "Inactive")
            {
                throw new ArgumentException(
                    "Invalid vehicle status.");
            }

            if (expectedStatus != "Available" &&
                expectedStatus != "Maintenance" &&
                expectedStatus != "Inactive")
            {
                throw new ArgumentException(
                    "Invalid current vehicle status.");
            }

            if (expectedStatus == newStatus)
            {
                throw new ArgumentException(
                    "Select a different status.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            UPDATE vehicles
            SET status = @newStatus
            WHERE vehicle_id = @id
            AND status = @expectedStatus";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@newStatus", newStatus);

                    command.Parameters.AddWithValue(
                        "@id", vehicleId);

                    command.Parameters.AddWithValue(
                        "@expectedStatus", expectedStatus);

                    int rows = command.ExecuteNonQuery();

                    if (rows == 0)
                    {
                        throw new InvalidOperationException(
                            "Vehicle status has changed or vehicle was not found. Reopen Vehicles and try again.");
                    }
                }
            }
        }

    }
}