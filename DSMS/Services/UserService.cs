using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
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

        private void EnsureAdmin()
        {
            if (Session.CurrentUser == null ||
                !Session.CurrentUser.CanManageUsers())
            {
                throw new UnauthorizedAccessException(
                    "You do not have permission to manage users.");
            }
        }

        public List<UserAccount> GetAllUsers()
        {
            EnsureAdmin();

            List<UserAccount> users = new List<UserAccount>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            SELECT
                u.user_id,
                u.full_name,
                u.username,
                u.role,
                u.instructor_id,
                i.full_name AS instructor_name,
                u.status,
                u.created_at
            FROM users u
            LEFT JOIN instructors i
                ON u.instructor_id = i.instructor_id
            ORDER BY u.user_id";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            users.Add(new UserAccount
                            {
                                UserId = reader.GetInt32("user_id"),

                                FullName = reader.GetString("full_name"),

                                Username = reader.GetString("username"),

                                Role = reader.GetString("role"),

                                InstructorId =
                                    reader["instructor_id"] == DBNull.Value
                                    ? (int?)null
                                    : reader.GetInt32("instructor_id"),

                                InstructorName =
                                    reader["instructor_name"] == DBNull.Value
                                    ? "—"
                                    : reader.GetString("instructor_name"),

                                Status = reader.GetString("status"),

                                CreatedAt =
                                    reader["created_at"] == DBNull.Value
                                    ? (DateTime?)null
                                    : reader.GetDateTime("created_at")
                            });
                        }
                    }
                }
            }

            return users;
        }

        // Paste these methods INSIDE the existing UserService class.
        // Keep Authenticate, GetAllUsers, EnsureAdmin and db unchanged.
        public List<InstructorOption> GetAvailableInstructors()
        {
            EnsureAdmin();
            var instructors = new List<InstructorOption>();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                string sql = @"SELECT i.instructor_id, i.full_name
            FROM instructors i
            WHERE i.status = 'Active'
            AND NOT EXISTS (SELECT 1 FROM users u
                WHERE u.instructor_id = i.instructor_id)
            ORDER BY i.full_name";
                using (var command = new MySqlCommand(sql, connection))
                using (var reader = command.ExecuteReader())
                {
                    while (reader.Read())
                        instructors.Add(new InstructorOption
                        {
                            InstructorId = reader.GetInt32("instructor_id"),
                            FullName = reader.GetString("full_name")
                        });
                }
            }
            return instructors;
        }

        public void CreateUser(string fullName, string username, string role,
            int? instructorId, string status, string password)
        {
            EnsureAdmin();
            fullName = (fullName ?? "").Trim();
            username = (username ?? "").Trim();
            if (fullName.Length == 0 || fullName.Length > 150)
                throw new ArgumentException("Enter a valid full name (1-150 characters).");
            if (username.Length == 0 || username.Length > 50 ||
                System.Text.RegularExpressions.Regex.IsMatch(username, @"\s"))
                throw new ArgumentException("Enter a username of 1-50 characters without spaces.");
            if (role != "Admin" && role != "Receptionist" && role != "Instructor")
                throw new ArgumentException("Select a valid role.");
            if (status != "Active" && status != "Inactive")
                throw new ArgumentException("Select a valid status.");
            if ((role == "Instructor") != instructorId.HasValue)
                throw new ArgumentException("Select an instructor only for the Instructor role.");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8 ||
                System.Text.Encoding.UTF8.GetByteCount(password) > 72)
                throw new ArgumentException("Use at least 8 characters and at most 72 UTF-8 bytes for the password.");

            string hash = BCrypt.Net.BCrypt.HashPassword(password);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    if (instructorId.HasValue)
                    {
                        using (var check = new MySqlCommand(@"SELECT instructor_id FROM instructors
                    WHERE instructor_id = @id AND status = 'Active' FOR UPDATE", connection, transaction))
                        {
                            check.Parameters.AddWithValue("@id", instructorId.Value);
                            if (check.ExecuteScalar() == null)
                                throw new ArgumentException("Select an active instructor.");
                        }
                    }
                    string sql = @"INSERT INTO users
                (full_name, username, password_hash, role, instructor_id, status)
                VALUES (@name, @username, @hash, @role, @instructor, @status)";
                    try
                    {
                        using (var command = new MySqlCommand(sql, connection, transaction))
                        {
                            command.Parameters.AddWithValue("@name", fullName);
                            command.Parameters.AddWithValue("@username", username);
                            command.Parameters.AddWithValue("@hash", hash);
                            command.Parameters.AddWithValue("@role", role);
                            command.Parameters.AddWithValue("@instructor", instructorId.HasValue ? (object)instructorId.Value : DBNull.Value);
                            command.Parameters.AddWithValue("@status", status);
                            command.ExecuteNonQuery();
                        }
                        transaction.Commit();
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                            throw new ArgumentException("Username already exists or instructor already has an account.");
                        throw;
                    }
                }
            }
        }

        // Add these methods inside the existing UserService class.
        public List<InstructorOption> GetInstructorsForEdit(int userId)
        {
            EnsureAdmin();
            var instructors = new List<InstructorOption>();
            using (var connection = db.GetConnection())
            {
                connection.Open();
                string sql = @"SELECT i.instructor_id, i.full_name
            FROM instructors i
            WHERE i.status = 'Active'
            AND NOT EXISTS (SELECT 1 FROM users u
                WHERE u.instructor_id = i.instructor_id AND u.user_id <> @userId)
            ORDER BY i.full_name";
                using (var command = new MySqlCommand(sql, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                            instructors.Add(new InstructorOption
                            {
                                InstructorId = reader.GetInt32("instructor_id"),
                                FullName = reader.GetString("full_name")
                            });
                    }
                }
            }
            return instructors;
        }

        public void UpdateUser(int userId, string fullName, string username,
            string role, int? instructorId, string status)
        {
            EnsureAdmin();
            fullName = (fullName ?? "").Trim();
            username = (username ?? "").Trim();
            if (userId <= 0)
                throw new ArgumentException("Select a valid user.");
            if (fullName.Length == 0 || fullName.Length > 150)
                throw new ArgumentException("Enter a valid full name (1-150 characters).");
            if (username.Length == 0 || username.Length > 50 ||
                System.Text.RegularExpressions.Regex.IsMatch(username, @"\s"))
                throw new ArgumentException("Enter a username of 1-50 characters without spaces.");
            if (role != "Admin" && role != "Receptionist" && role != "Instructor")
                throw new ArgumentException("Select a valid role.");
            if (status != "Active" && status != "Inactive")
                throw new ArgumentException("Select a valid status.");
            if ((role == "Instructor") != instructorId.HasValue)
                throw new ArgumentException("Select an instructor only for the Instructor role.");
            int actorId = Session.CurrentUser.UserId;
            if (userId == actorId && (role != "Admin" || status != "Active"))
                throw new ArgumentException("You cannot remove your own Admin role or deactivate your own account.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    // Serialize edits affecting administrators; recheck the signed-in actor.
                    var activeAdmins = new List<int>();
                    using (var check = new MySqlCommand(@"SELECT user_id FROM users
                WHERE role = 'Admin' AND status = 'Active'
                ORDER BY user_id FOR UPDATE", connection, transaction))
                    using (var reader = check.ExecuteReader())
                    {
                        while (reader.Read()) activeAdmins.Add(reader.GetInt32("user_id"));
                    }
                    if (!activeAdmins.Contains(actorId))
                        throw new UnauthorizedAccessException("Your administrator access has changed. Sign in again.");
                    if (activeAdmins.Count == 1 && activeAdmins.Contains(userId) &&
                        (role != "Admin" || status != "Active"))
                        throw new ArgumentException("At least one active administrator is required.");
                    if (instructorId.HasValue)
                    {
                        using (var check = new MySqlCommand(@"SELECT instructor_id FROM instructors
                    WHERE instructor_id = @id AND status = 'Active' FOR UPDATE", connection, transaction))
                        {
                            check.Parameters.AddWithValue("@id", instructorId.Value);
                            if (check.ExecuteScalar() == null)
                                throw new ArgumentException("Select an active instructor.");
                        }
                    }
                    using (var check = new MySqlCommand(@"SELECT user_id FROM users
                WHERE user_id = @id FOR UPDATE", connection, transaction))
                    {
                        check.Parameters.AddWithValue("@id", userId);
                        if (check.ExecuteScalar() == null)
                            throw new ArgumentException("This account no longer exists. Reopen User Management.");
                    }
                    try
                    {
                        string sql = @"UPDATE users SET full_name = @name, username = @username,
                    role = @role, instructor_id = @instructor, status = @status
                    WHERE user_id = @id";
                        using (var command = new MySqlCommand(sql, connection, transaction))
                        {
                            command.Parameters.AddWithValue("@name", fullName);
                            command.Parameters.AddWithValue("@username", username);
                            command.Parameters.AddWithValue("@role", role);
                            command.Parameters.AddWithValue("@instructor", instructorId.HasValue ? (object)instructorId.Value : DBNull.Value);
                            command.Parameters.AddWithValue("@status", status);
                            command.Parameters.AddWithValue("@id", userId);
                            command.ExecuteNonQuery();
                        }
                        transaction.Commit();
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                            throw new ArgumentException("Username already exists or instructor already has an account.");
                        throw;
                    }
                }
            }
        }

        // Add inside the existing UserService class.
        public void ChangeUserStatus(int userId, string newStatus)
        {
            EnsureAdmin();
            if (userId <= 0 || (newStatus != "Active" && newStatus != "Inactive"))
                throw new ArgumentException("Invalid account or status.");

            int actorId = Session.CurrentUser.UserId;
            if (userId == actorId && newStatus == "Inactive")
                throw new ArgumentException("You cannot deactivate your own account.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    var activeAdmins = new List<int>();
                    using (var command = new MySqlCommand(@"SELECT user_id FROM users
                WHERE role = 'Admin' AND status = 'Active'
                ORDER BY user_id FOR UPDATE", connection, transaction))
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read()) activeAdmins.Add(reader.GetInt32("user_id"));
                    }
                    if (!activeAdmins.Contains(actorId))
                        throw new UnauthorizedAccessException("Your administrator access has changed. Sign in again.");
                    if (newStatus == "Inactive" && activeAdmins.Count == 1 && activeAdmins.Contains(userId))
                        throw new ArgumentException("At least one active administrator is required.");

                    string role;
                    int? instructorId;
                    using (var command = new MySqlCommand(@"SELECT role, instructor_id
                FROM users WHERE user_id = @id FOR UPDATE", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", userId);
                        using (var reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                                throw new ArgumentException("This account no longer exists.");
                            role = reader.GetString("role");
                            instructorId = reader["instructor_id"] == DBNull.Value
                                ? (int?)null : reader.GetInt32("instructor_id");
                        }
                    }
                    if (newStatus == "Active" && role == "Instructor")
                    {
                        if (!instructorId.HasValue)
                            throw new ArgumentException("This account has no linked instructor.");
                        using (var command = new MySqlCommand(@"SELECT instructor_id FROM instructors
                    WHERE instructor_id = @id AND status = 'Active' FOR UPDATE", connection, transaction))
                        {
                            command.Parameters.AddWithValue("@id", instructorId.Value);
                            if (command.ExecuteScalar() == null)
                                throw new ArgumentException("The linked instructor must be active.");
                        }
                    }
                    using (var command = new MySqlCommand(@"UPDATE users SET status = @status
                WHERE user_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@status", newStatus);
                        command.Parameters.AddWithValue("@id", userId);
                        command.ExecuteNonQuery();
                    }
                    transaction.Commit();
                }
            }
        }

        // Add inside the existing UserService class.
        public void ResetPassword(int userId, string password)
        {
            EnsureAdmin();
            if (userId <= 0)
                throw new ArgumentException("Invalid account.");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 8 ||
                System.Text.Encoding.UTF8.GetByteCount(password) > 72)
                throw new ArgumentException("Use at least 8 characters and at most 72 UTF-8 bytes for the password.");

            int actorId = Session.CurrentUser.UserId;
            string hash = BCrypt.Net.BCrypt.HashPassword(password);
            using (var connection = db.GetConnection())
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                {
                    using (var command = new MySqlCommand(@"SELECT user_id FROM users
                WHERE user_id = @id AND role = 'Admin' AND status = 'Active'
                FOR UPDATE", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@id", actorId);
                        if (command.ExecuteScalar() == null)
                            throw new UnauthorizedAccessException("Your administrator access has changed. Sign in again.");
                    }
                    using (var command = new MySqlCommand(@"UPDATE users SET password_hash = @hash
                WHERE user_id = @id", connection, transaction))
                    {
                        command.Parameters.AddWithValue("@hash", hash);
                        command.Parameters.AddWithValue("@id", userId);
                        if (command.ExecuteNonQuery() != 1)
                            throw new ArgumentException("This account no longer exists.");
                    }
                    transaction.Commit();
                }
            }
        }


    }
}