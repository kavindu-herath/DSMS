using System;

namespace DSMS.Models
{
    public class Examination
    {
        public int ExaminationId { get; set; }
        public int EnrollmentId { get; set; }
        public string ExamType { get; set; }
        public DateTime ExamDate { get; set; }
        public TimeSpan ExamTime { get; set; }
        public int AttemptNumber { get; set; }
        public string Status { get; set; }
        public string Remarks { get; set; }
        public DateTime? ResultRecordedAt { get; set; }
        public DateTime CreatedAt { get; set; }

        // Display properties from related records.
        public int StudentId { get; set; }
        public string StudentName { get; set; }
        public string PackageName { get; set; }

        public string DateLabel
        {
            get { return ExamDate.ToString("dd MMM yyyy"); }
        }

        public string TimeLabel
        {
            get { return ExamTime.ToString(@"hh\:mm"); }
        }
    }
}

