using DSMS.Database;
using DSMS.Models;
using MySql.Data.MySqlClient;

namespace DSMS.Services
{
    public class UserService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        public User Authenticate(
            string username,
            string password)
        {
            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        u.user_id,
                        u.full_name,
                        u.username,
                        u.password_hash,
                        u.role,
                        u.instructor_id
                    FROM users u
                    LEFT JOIN instructors i
                        ON u.instructor_id = i.instructor_id
                    WHERE u.username = @username
                    AND u.status = 'Active'
                    AND (
                        u.role <> 'Instructor'
                        OR i.status = 'Active'
                    )
                    LIMIT 1";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@username", username);

                    using (var reader = command.ExecuteReader())
                    {
                        if (!reader.Read())
                        {
                            return null;
                        }

                        string passwordHash =
                            reader.GetString("password_hash");

                        bool isPasswordValid =
                            BCrypt.Net.BCrypt.Verify(
                                password,
                                passwordHash);

                        if (!isPasswordValid)
                        {
                            return null;
                        }

                        int userId =
                            reader.GetInt32("user_id");

                        string fullName =
                            reader.GetString("full_name");

                        string dbUsername =
                            reader.GetString("username");

                        string role =
                            reader.GetString("role");

                        switch (role)
                        {
                            case "Admin":

                                return new Admin(
                                    userId,
                                    fullName,
                                    dbUsername);

                            case "Receptionist":

                                return new Receptionist(
                                    userId,
                                    fullName,
                                    dbUsername);

                            case "Instructor":

                                int instructorId =
                                    reader.GetInt32(
                                        "instructor_id");

                                return new InstructorUser(
                                    userId,
                                    fullName,
                                    dbUsername,
                                    instructorId);

                            default:

                                return null;
                        }
                    }
                }
            }
        }
    }
}