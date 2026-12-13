using System;

namespace DSMS.Models
{
    public class TrainingProgress
    {
        public int StudentId { get; set; }

        public int EnrollmentId { get; set; }

        public string StudentName { get; set; }

        public string PackageName { get; set; }

        public string EnrollmentStatus { get; set; }

        // Required Lessons

        public int RequiredTheoryLessons { get; set; }

        public int RequiredPracticalLessons { get; set; }

        // Completed Lessons

        public int CompletedTheoryLessons { get; set; }

        public int CompletedPracticalLessons { get; set; }

        // Attendance Statistics

        public int ScheduledLessons { get; set; }

        public int AbsentLessons { get; set; }

        public int CancelledLessons { get; set; }

        // Total Required Lessons

        public int TotalLessons
        {
            get
            {
                return RequiredTheoryLessons +
                       RequiredPracticalLessons;
            }
        }

        // Total Completed Lessons

        public int CompletedLessons
        {
            get
            {
                return CompletedTheoryLessons +
                       CompletedPracticalLessons;
            }
        }

        // Remaining Theory Lessons

        public int RemainingTheoryLessons
        {
            get
            {
                return Math.Max(
                    0,
                    RequiredTheoryLessons -
                    CompletedTheoryLessons);
            }
        }

        // Remaining Practical Lessons

        public int RemainingPracticalLessons
        {
            get
            {
                return Math.Max(
                    0,
                    RequiredPracticalLessons -
                    CompletedPracticalLessons);
            }
        }

        // Total Remaining Lessons

        public int RemainingLessons
        {
            get
            {
                return RemainingTheoryLessons +
                       RemainingPracticalLessons;
            }
        }

        // Theory Progress Percentage

        public double TheoryProgress
        {
            get
            {
                return CalculateProgress(
                    CompletedTheoryLessons,
                    RequiredTheoryLessons);
            }
        }

        // Practical Progress Percentage

        public double PracticalProgress
        {
            get
            {
                return CalculateProgress(
                    CompletedPracticalLessons,
                    RequiredPracticalLessons);
            }
        }

        // Overall Progress Percentage

        public double OverallProgress
        {
            get
            {
                int completedRequiredLessons =
                    Math.Min(
                        CompletedTheoryLessons,
                        RequiredTheoryLessons)
                    +
                    Math.Min(
                        CompletedPracticalLessons,
                        RequiredPracticalLessons);

                return CalculateProgress(
                    completedRequiredLessons,
                    TotalLessons);
            }
        }

        // Reusable Percentage Calculation

        private double CalculateProgress(
            int completed,
            int required)
        {
            if (required <= 0)
            {
                return 0;
            }

            double percentage =
                (double)completed / required * 100;

            return Math.Round(
                Math.Max(
                    0,
                    Math.Min(100, percentage)),
                2);
        }
    }
}