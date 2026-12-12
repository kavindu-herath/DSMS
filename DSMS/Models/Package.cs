namespace DSMS.Models
{
    public class Package
    {
        public int PackageId { get; set; }

        public string PackageName { get; set; }

        public string VehicleCategory { get; set; }

        public string Transmission { get; set; }

        public decimal PackageFee { get; set; }

        public int TheoryLessons { get; set; }

        public int PracticalLessons { get; set; }

        public string Description { get; set; }

        public string Status { get; set; }
    }
}