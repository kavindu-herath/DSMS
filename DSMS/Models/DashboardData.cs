
using System;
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

        // Instructor Dashboard Statistics
        public int MyStudents { get; set; }
        public int MyCompletedLessons { get; set; }

        // Authoritative Sri Lankan Database Date and Time
        public DateTime SchoolDateTime { get; set; }

        // Examination Statistics
        public int UpcomingExams { get; set; }
        public int UpcomingTheoryExams { get; set; }
        public int UpcomingPracticalExams { get; set; }
        public int TodayExams { get; set; }

        // Dashboard Chart Data

        // Chart 1 - Student Enrollment
        public List<DashboardChartPoint> EnrollmentChartData { get; set; }
            = new List<DashboardChartPoint>();

        // Chart 2 - Training Progress
        public List<DashboardChartPoint> TrainingProgressChartData { get; set; }
            = new List<DashboardChartPoint>();

        // Chart 3 - Payment Status
        public List<DashboardChartPoint> PaymentChartData { get; set; }
            = new List<DashboardChartPoint>();

        // Chart 4 - Monthly Student Registrations
        public List<MonthlyRegistrationData> MonthlyRegistrationChartData { get; set; }
            = new List<MonthlyRegistrationData>();
    }

    // General Chart Data
    public class DashboardChartPoint
    {
        public string Label { get; set; }
        public int Value { get; set; }
    }

    // Monthly Registration Chart Data
    public class MonthlyRegistrationData
    {
        public string Month { get; set; }
        public int Registrations { get; set; }
    }
}
