using System;

namespace DSMS.Models
{
    public class UserAccount
    {
        public int UserId { get; set; }

        public string FullName { get; set; }

        public string Username { get; set; }

        public string Role { get; set; }

        public int? InstructorId { get; set; }

        public string InstructorName { get; set; }

        public string Status { get; set; }

        public DateTime? CreatedAt { get; set; }
    }
}
