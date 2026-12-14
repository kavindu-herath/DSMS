using System;
using System.Data;

namespace DSMS.Models
{
    public enum ReportKind
    {
        Students, Enrollments, Instructors, Vehicles, Bookings, Attendance,
        TrainingProgress, Examinations, ExamStatistics, Payments,
        DailyIncome, WeeklyIncome, MonthlyIncome, Outstanding
    }

    public sealed class ReportOption
    {
        public ReportKind Kind { get; private set; }
        public string Title { get; private set; }
        public string Description { get; private set; }
        public ReportOption(ReportKind kind, string title, string description)
        {
            Kind = kind; Title = title; Description = description;
        }
    }

    public sealed class ReportData
    {
        public ReportOption Option { get; private set; }
        public DateTime From { get; private set; }
        public DateTime To { get; private set; }
        public DateTime GeneratedAt { get; private set; }
        public bool AllEnrollmentDates { get; private set; }
        public DataTable Rows { get; private set; }
        internal ReportData(ReportOption option, DateTime from, DateTime to,
            DateTime generatedAt, DataTable rows, bool allEnrollmentDates)
        {
            Option = option; From = from; To = to;
            GeneratedAt = generatedAt; Rows = rows;
            AllEnrollmentDates = allEnrollmentDates;
        }
    }
}
