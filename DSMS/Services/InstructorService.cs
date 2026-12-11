using System;
using System.Collections.Generic;
using DSMS.Database;
using DSMS.Helpers;
using DSMS.Models;
using MySql.Data.MySqlClient;
using System.Text.RegularExpressions;
using System.Linq;

namespace DSMS.Services
{
    public class InstructorService
    {
        private readonly DatabaseConnection db =
            new DatabaseConnection();

        private void EnsureViewPermission()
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
                    "You do not have permission to view instructors.");
            }
        }

        private void EnsureAdmin()
        {
            if (Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != "Admin")
            {
                throw new UnauthorizedAccessException(
                    "Only administrators can manage instructors.");
            }
        }

        public List<Instructor> GetAllInstructors()
        {
            EnsureViewPermission();

            List<Instructor> instructors =
                new List<Instructor>();

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
                    SELECT
                        instructor_id,
                        full_name,
                        nic,
                        phone,
                        address,
                        license_number,
                        vehicle_category,
                        qualifications,
                        working_days,
                        start_time,
                        end_time,
                        status
                    FROM instructors
                    ORDER BY instructor_id DESC";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    using (var reader =
                        command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            instructors.Add(new Instructor
                            {
                                InstructorId =
                                    reader.GetInt32("instructor_id"),

                                FullName =
                                    reader.GetString("full_name"),

                                NIC =
                                    reader.GetString("nic"),

                                Phone =
                                    reader.GetString("phone"),

                                Address =
                                    Convert.ToString(reader["address"]),

                                LicenseNumber =
                                    reader.GetString("license_number"),

                                VehicleCategory =
                                    Convert.ToString(
                                        reader["vehicle_category"]),

                                Qualifications =
                                    Convert.ToString(
                                        reader["qualifications"]),

                                WorkingDays =
                                    Convert.ToString(
                                        reader["working_days"]),

                                StartTime =
                                    (TimeSpan)reader["start_time"],

                                EndTime =
                                    (TimeSpan)reader["end_time"],

                                Status =
                                    reader.GetString("status")
                            });
                        }
                    }
                }
            }

            return instructors;
        }


        public void RegisterInstructor(Instructor instructor)
        {
            EnsureAdmin();
            ValidateInstructor(instructor);

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            INSERT INTO instructors
            (
                full_name, nic, phone, address,
                license_number, vehicle_category,
                qualifications, working_days,
                start_time, end_time, status
            )
            VALUES
            (
                @name, @nic, @phone, @address,
                @license, @category,
                @qualifications, @days,
                @start, @end, @status
            )";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@name", instructor.FullName.Trim());

                    command.Parameters.AddWithValue(
                        "@nic", instructor.NIC.Trim().ToUpperInvariant());

                    command.Parameters.AddWithValue(
                        "@phone", instructor.Phone.Trim());

                    command.Parameters.AddWithValue(
                        "@address", instructor.Address ?? "");

                    command.Parameters.AddWithValue(
                        "@license", instructor.LicenseNumber.Trim());

                    command.Parameters.AddWithValue(
                        "@category", instructor.VehicleCategory.Trim());

                    command.Parameters.AddWithValue(
                        "@qualifications", instructor.Qualifications ?? "");

                    command.Parameters.AddWithValue(
                        "@days", instructor.WorkingDays.Trim());

                    command.Parameters.AddWithValue(
                        "@start", instructor.StartTime);

                    command.Parameters.AddWithValue(
                        "@end", instructor.EndTime);

                    command.Parameters.AddWithValue(
                        "@status", instructor.Status);

                    try
                    {
                        command.ExecuteNonQuery();
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                        {
                            throw new InvalidOperationException(
                                "NIC or driving license number already exists.",
                                ex);
                        }

                        throw;
                    }
                }
            }
        }

        private void ValidateInstructor(Instructor instructor)
        {
            if (instructor == null)
                throw new ArgumentNullException("instructor");

            if (string.IsNullOrWhiteSpace(instructor.FullName) ||
                instructor.FullName.Trim().Length > 150)
            {
                throw new Exception("Enter a valid full name.");
            }

            if (!Regex.IsMatch(
                (instructor.NIC ?? "").Trim(),
                @"^([0-9]{9}[vVxX]|[0-9]{12})$"))
            {
                throw new Exception("Enter a valid NIC number.");
            }

            if (!Regex.IsMatch(
                (instructor.Phone ?? "").Trim(),
                @"^(0[0-9]{9}|\+94[0-9]{9})$"))
            {
                throw new Exception("Enter a valid phone number.");
            }

            if (string.IsNullOrWhiteSpace(instructor.LicenseNumber) ||
                instructor.LicenseNumber.Trim().Length > 30)
            {
                throw new Exception(
                    "Enter a valid driving license number.");
            }

            if (string.IsNullOrWhiteSpace(instructor.VehicleCategory) ||
                instructor.VehicleCategory.Trim().Length > 30)
            {
                throw new Exception("Enter a vehicle category.");
            }

            if ((instructor.Address ?? "").Length > 255)
                throw new Exception("Address is too long.");

            if ((instructor.Qualifications ?? "").Length > 255)
                throw new Exception("Qualifications are too long.");

            string[] validDays =
            {
        "Mon", "Tue", "Wed", "Thu",
        "Fri", "Sat", "Sun"
    };

            string[] selectedDays =
                (instructor.WorkingDays ?? "")
                .Split(',')
                .Select(day => day.Trim())
                .Where(day => day.Length > 0)
                .ToArray();

            if (selectedDays.Length == 0 ||
                selectedDays.Any(day => !validDays.Contains(day)) ||
                selectedDays.Distinct().Count() != selectedDays.Length ||
                instructor.WorkingDays.Length > 50)
            {
                throw new Exception("Select valid working days.");
            }

            if (instructor.StartTime < TimeSpan.Zero ||
                instructor.EndTime >= TimeSpan.FromDays(1) ||
                instructor.StartTime >= instructor.EndTime)
            {
                throw new Exception("Enter valid working hours.");
            }

            if (instructor.Status != "Active" &&
                instructor.Status != "Inactive")
            {
                throw new Exception("Select a valid status.");
            }
        }

        public void UpdateInstructor(Instructor instructor)
        {
            EnsureAdmin();
            ValidateInstructor(instructor);
            if (instructor.InstructorId <= 0)
                throw new ArgumentException("Select a valid instructor.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                string query = @"
                    UPDATE instructors SET
                        full_name = @name, nic = @nic,
                        phone = @phone, address = @address,
                        license_number = @license,
                        vehicle_category = @category,
                        qualifications = @qualifications,
                        working_days = @days,
                        start_time = @start, end_time = @end
                    WHERE instructor_id = @id";

                using (var command = new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@id", instructor.InstructorId);
                    command.Parameters.AddWithValue("@name", instructor.FullName.Trim());
                    command.Parameters.AddWithValue("@nic", instructor.NIC.Trim().ToUpperInvariant());
                    command.Parameters.AddWithValue("@phone", instructor.Phone.Trim());
                    command.Parameters.AddWithValue("@address", instructor.Address ?? "");
                    command.Parameters.AddWithValue("@license", instructor.LicenseNumber.Trim());
                    command.Parameters.AddWithValue("@category", instructor.VehicleCategory.Trim());
                    command.Parameters.AddWithValue("@qualifications", instructor.Qualifications ?? "");
                    command.Parameters.AddWithValue("@days", instructor.WorkingDays.Trim());
                    command.Parameters.AddWithValue("@start", instructor.StartTime);
                    command.Parameters.AddWithValue("@end", instructor.EndTime);
                    try
                    {
                        if (command.ExecuteNonQuery() == 0)
                        {
                            using (var check = new MySqlCommand(
                                "SELECT COUNT(*) FROM instructors WHERE instructor_id = @id", connection))
                            {
                                check.Parameters.AddWithValue("@id", instructor.InstructorId);
                                if (Convert.ToInt32(check.ExecuteScalar()) == 0)
                                    throw new InvalidOperationException("Instructor no longer exists.");
                            }
                        }
                    }
                    catch (MySqlException ex)
                    {
                        if (ex.Number == 1062)
                            throw new InvalidOperationException("NIC or driving license number already exists.", ex);
                        throw;
                    }
                }
            }
        }

        public void ChangeInstructorStatus(int instructorId, string expectedStatus, string newStatus)
        {
            EnsureAdmin();
            if (instructorId <= 0)
                throw new ArgumentException("Select a valid instructor.");
            if ((expectedStatus != "Active" && expectedStatus != "Inactive") ||
                (newStatus != "Active" && newStatus != "Inactive") || expectedStatus == newStatus)
                throw new ArgumentException("Invalid status change.");

            using (var connection = db.GetConnection())
            {
                connection.Open();
                const string query = @"UPDATE instructors SET status = @newStatus
                    WHERE instructor_id = @id AND status = @expectedStatus";
                using (var command = new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@id", instructorId);
                    command.Parameters.AddWithValue("@expectedStatus", expectedStatus);
                    command.Parameters.AddWithValue("@newStatus", newStatus);
                    if (command.ExecuteNonQuery() != 1)
                        throw new InvalidOperationException("Instructor status has changed or the record no longer exists. Please select the instructor again.");
                }
            }
        }

        public Instructor GetMyProfile()
        {
            InstructorUser user =
                Session.CurrentUser as InstructorUser;

            if (user == null)
            {
                throw new UnauthorizedAccessException(
                    "Only instructors can access this profile.");
            }

            using (var connection = db.GetConnection())
            {
                connection.Open();

                string query = @"
            SELECT
                instructor_id,
                full_name,
                nic,
                phone,
                address,
                license_number,
                vehicle_category,
                qualifications,
                working_days,
                start_time,
                end_time,
                status
            FROM instructors
            WHERE instructor_id = @id
              AND status = 'Active'";

                using (var command =
                    new MySqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue(
                        "@id", user.InstructorId);

                    using (var reader =
                        command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new Instructor
                            {
                                InstructorId =
                                    reader.GetInt32("instructor_id"),

                                FullName =
                                    reader.GetString("full_name"),

                                NIC =
                                    reader.GetString("nic"),

                                Phone =
                                    reader.GetString("phone"),

                                Address =
                                    Convert.ToString(reader["address"]),

                                LicenseNumber =
                                    reader.GetString("license_number"),

                                VehicleCategory =
                                    Convert.ToString(
                                        reader["vehicle_category"]),

                                Qualifications =
                                    Convert.ToString(
                                        reader["qualifications"]),

                                WorkingDays =
                                    Convert.ToString(
                                        reader["working_days"]),

                                StartTime =
                                    (TimeSpan)reader["start_time"],

                                EndTime =
                                    (TimeSpan)reader["end_time"],

                                Status =
                                    reader.GetString("status")
                            };
                        }
                    }
                }
            }

            throw new InvalidOperationException(
                "Active instructor profile not found.");
        }


    }
}
