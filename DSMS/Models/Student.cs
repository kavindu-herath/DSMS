using System;

namespace DSMS.Models
{
    public class Student
    {
        public int StudentId { get; set; }

        public string FullName { get; set; }

        public string NIC { get; set; }

        public DateTime DateOfBirth { get; set; }

        public string Gender { get; set; }

        public string Phone { get; set; }

        public string Email { get; set; }

        public string Address { get; set; }

        public DateTime RegistrationDate { get; set; }

        public string Status { get; set; }
    }
}
