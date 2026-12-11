using System;

namespace DSMS.Models
{
    public class Instructor
    {
        public int InstructorId { get; set; }

        public string FullName { get; set; }

        public string NIC { get; set; }

        public string Phone { get; set; }

        public string Address { get; set; }

        public string LicenseNumber { get; set; }

        public string VehicleCategory { get; set; }

        public string Qualifications { get; set; }

        public string WorkingDays { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public string Status { get; set; }
    }
}
