using System;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class DashboardService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        public DashboardData GetStudentStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            string role = Session.CurrentUser.GetRole();

            if (role != "Admin" && role != "Receptionist")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_students,
                        COUNT(CASE WHEN status = 'Active'
                            THEN 1 END) AS active_students,
                        COUNT(CASE WHEN status = 'Inactive'
                            THEN 1 END) AS inactive_students
                    FROM students";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalStudents =
                                reader.GetInt32("total_students");

                            data.ActiveStudents =
                                reader.GetInt32("active_students");

                            data.InactiveStudents =
                                reader.GetInt32("inactive_students");
                        }
                    }
                }
            }

            return data;
        }

        // Get Instructor Statistics

        public DashboardData GetInstructorStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            if (Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_instructors,

                        COUNT(CASE
                            WHEN status = 'Active'
                            THEN 1 END)
                            AS active_instructors,

                        COUNT(CASE
                            WHEN status = 'Inactive'
                            THEN 1 END)
                            AS inactive_instructors

                    FROM instructors";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalInstructors =
                                reader.GetInt32(
                                    "total_instructors");

                            data.ActiveInstructors =
                                reader.GetInt32(
                                    "active_instructors");

                            data.InactiveInstructors =
                                reader.GetInt32(
                                    "inactive_instructors");
                        }
                    }
                }
            }

            return data;
        }

        // Get Vehicle Statistics

        public DashboardData GetVehicleStatistics()
        {
            if (Session.CurrentUser == null)
            {
                throw new UnauthorizedAccessException(
                    "Please log in first.");
            }

            if (Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Access denied.");
            }

            DashboardData data = new DashboardData();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        COUNT(*) AS total_vehicles,

                        COUNT(CASE
                            WHEN status = 'Available'
                            THEN 1 END)
                            AS available_vehicles,

                        COUNT(CASE
                            WHEN status = 'Maintenance'
                            THEN 1 END)
                            AS maintenance_vehicles,

                        COUNT(CASE
                            WHEN status = 'Inactive'
                            THEN 1 END)
                            AS inactive_vehicles

                    FROM vehicles";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            data.TotalVehicles =
                                reader.GetInt32(
                                    "total_vehicles");

                            data.AvailableVehicles =
                                reader.GetInt32(
                                    "available_vehicles");

                            data.MaintenanceVehicles =
                                reader.GetInt32(
                                    "maintenance_vehicles");

                            data.InactiveVehicles =
                                reader.GetInt32(
                                    "inactive_vehicles");
                        }
                    }
                }
            }

            return data;
        }


    }
}
