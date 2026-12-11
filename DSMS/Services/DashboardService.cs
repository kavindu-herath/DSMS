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
    }
}
