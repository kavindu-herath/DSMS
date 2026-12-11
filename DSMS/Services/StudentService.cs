using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class StudentService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        private void EnsurePermission()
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
                    "You do not have permission to manage students.");
            }
        }

        public List<Student> GetAllStudents()
        {
            EnsurePermission();

            List<Student> students = new List<Student>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        student_id,
                        full_name,
                        nic,
                        date_of_birth,
                        gender,
                        phone,
                        email,
                        address,
                        registration_date,
                        status
                    FROM students
                    ORDER BY student_id DESC";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            students.Add(new Student
                            {
                                StudentId =
                                    reader.GetInt32("student_id"),

                                FullName =
                                    reader.GetString("full_name"),

                                NIC =
                                    reader.GetString("nic"),

                                DateOfBirth =
                                    reader.GetDateTime("date_of_birth"),

                                Gender =
                                    reader.GetString("gender"),

                                Phone =
                                    reader.GetString("phone"),

                                Email =
                                    reader["email"] == DBNull.Value
                                    ? string.Empty
                                    : reader.GetString("email"),

                                Address =
                                    reader.GetString("address"),

                                RegistrationDate =
                                    reader.GetDateTime("registration_date"),

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return students;
        }
    }
}
