using System.Collections.Generic;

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


        // Lesson Statistics

        public int TodayLessons { get; set; }

        public int ScheduledLessons { get; set; }

        public int CompletedLessons { get; set; }

        public int CancelledLessons { get; set; }

        public int AbsentLessons { get; set; }


        // Today's Lesson Schedule

        public List<Booking> TodaySchedule { get; set; }
            = new List<Booking>();


        // Payment Statistics

        public int PendingPayments { get; set; }

        public int FullyPaidEnrollments { get; set; }

        public decimal OutstandingAmount { get; set; }

        public decimal TodayCollections { get; set; }

        public int ActivePendingPayments { get; set; }
        public int CompletedPendingPayments { get; set; }

        public decimal ActiveOutstandingAmount { get; set; }
        public decimal CompletedOutstandingAmount { get; set; }

        // Instructor Dashboard Statistics

        public int MyStudents { get; set; }

        public int MyCompletedLessons { get; set; }
        
        // Examination Statistics

        public int UpcomingExams { get; set; }

        public int UpcomingTheoryExams { get; set; }

        public int UpcomingPracticalExams { get; set; }

        public int TodayExams { get; set; }
    }
}
