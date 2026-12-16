using System;
using System.Collections.Generic;
using System.Linq;

namespace DSMS.Models
{
    public class StudentHistoryData
    {
        public Student StudentDetails { get; set; }

        public List<Enrollment> Enrollments { get; set; }
            = new List<Enrollment>();

        public List<Booking> Lessons { get; set; }
            = new List<Booking>();

        public List<Payment> Payments { get; set; }
            = new List<Payment>();


        // Total Course Enrollments

        public int TotalEnrollments
        {
            get
            {
                return Enrollments.Count;
            }
        }


        // Active Course Enrollments

        public int ActiveEnrollments
        {
            get
            {
                return Enrollments.Count(
                    e => e.Status == "Active");
            }
        }


        // Completed Lessons

        public int CompletedLessons
        {
            get
            {
                return Lessons.Count(
                    b => b.Status == "Completed");
            }
        }


        // Required Theory Lessons

        public int RequiredTheoryLessons
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => e.TheoryLessons);
            }
        }


        // Required Practical Lessons

        public int RequiredPracticalLessons
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => e.PracticalLessons);
            }
        }


        // Total Course Fee

        public decimal TotalFee
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => e.FinalFee);
            }
        }


        // Total Historical Payments

        public decimal TotalPaid
        {
            get
            {
                return Payments.Sum(p => p.Amount);
            }
        }


        // Payments for Active Enrollments

        public decimal ActiveEnrollmentPaid
        {
            get
            {
                return Payments
                    .Where(p => Enrollments.Any(
                        e => e.EnrollmentId == p.EnrollmentId
                        && e.Status == "Active"))
                    .Sum(p => p.Amount);
            }
        }



        // Outstanding Balance

        public decimal OutstandingAmount
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => Math.Max(
                        0m,
                        e.FinalFee -
                        Payments
                            .Where(p => p.EnrollmentId ==
                                e.EnrollmentId)
                            .Sum(p => p.Amount)));
            }
        }

        // Examination History

        public List<Examination> Examinations { get; set; }
            = new List<Examination>();


        public int TotalExaminations
        {
            get
            {
                return Examinations.Count;
            }
        }


        public int PassedExaminations
        {
            get
            {
                return Examinations.Count(
                    x => x.Status == "Passed");
            }
        }


        public int FailedExaminations
        {
            get
            {
                return Examinations.Count(
                    x => x.Status == "Failed");
            }
        }


        public int ScheduledExaminations
        {
            get
            {
                return Examinations.Count(
                    x => x.Status == "Scheduled");
            }
        }


        public int AbsentExaminations
        {
            get
            {
                return Examinations.Count(
                    x => x.Status == "Absent");
            }
        }


        public int CancelledExaminations
        {
            get
            {
                return Examinations.Count(
                    x => x.Status == "Cancelled");
            }
        }


        // Completed Theory Lessons for Active Courses

        public int CompletedTheoryLessons
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => Math.Min(
                        e.TheoryLessons,
                        Lessons.Count(b =>
                            b.EnrollmentId == e.EnrollmentId &&
                            b.LessonType == "Theory" &&
                            b.Status == "Completed")));
            }
        }


        // Completed Practical Lessons for Active Courses

        public int CompletedPracticalLessons
        {
            get
            {
                return Enrollments
                    .Where(e => e.Status == "Active")
                    .Sum(e => Math.Min(
                        e.PracticalLessons,
                        Lessons.Count(b =>
                            b.EnrollmentId == e.EnrollmentId &&
                            b.LessonType == "Practical" &&
                            b.Status == "Completed")));
            }
        }


        // Remaining Theory Lessons

        public int RemainingTheoryLessons
        {
            get
            {
                return RequiredTheoryLessons -
                    CompletedTheoryLessons;
            }
        }


        // Remaining Practical Lessons

        public int RemainingPracticalLessons
        {
            get
            {
                return RequiredPracticalLessons -
                    CompletedPracticalLessons;
            }
        }


        // Overall Training Progress

        public double TrainingProgress
        {
            get
            {
                int required =
                    RequiredTheoryLessons +
                    RequiredPracticalLessons;

                if (required == 0)
                    return 0;

                int completed =
                    CompletedTheoryLessons +
                    CompletedPracticalLessons;

                return Math.Round(
                    completed * 100.0 / required, 2);
            }
        }
    }
}
