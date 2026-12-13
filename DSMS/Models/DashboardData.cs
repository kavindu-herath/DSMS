namespace DSMS.Models
{
    public class DashboardData
    {
        // Student Statistics

        public int TotalStudents { get; set; }

        public int ActiveStudents { get; set; }

        public int InactiveStudents { get; set; }


        // Instructor Statistics

        public int TotalInstructors { get; set; }

        public int ActiveInstructors { get; set; }

        public int InactiveInstructors { get; set; }


        // Vehicle Statistics

        public int TotalVehicles { get; set; }

        public int AvailableVehicles { get; set; }

        public int MaintenanceVehicles { get; set; }

        public int InactiveVehicles { get; set; }
    }
}
