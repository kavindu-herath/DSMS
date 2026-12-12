using System;

namespace DSMS.Models
{
    public class Enrollment
    {
        public int EnrollmentId { get; set; }

        public int StudentId { get; set; }

        public int PackageId { get; set; }

        public decimal CourseFee { get; set; }

        public decimal DiscountPercent { get; set; }

        public decimal FinalFee { get; set; }

        public int TheoryLessons { get; set; }

        public int PracticalLessons { get; set; }

        public string VehicleCategory { get; set; }

        public string Transmission { get; set; }

        public DateTime EnrollmentDate { get; set; }

        public string Status { get; set; }

        // Display properties for the UI

        public string StudentName { get; set; }

        public string StudentNIC { get; set; }

        public string PackageName { get; set; }
    }
}