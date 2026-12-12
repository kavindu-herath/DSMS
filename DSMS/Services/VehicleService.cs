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
    }
}