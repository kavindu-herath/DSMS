using System;

namespace DSMS.Models
{
    public class Booking
    {
        public int BookingId { get; set; }
        public int EnrollmentId { get; set; }
        public int InstructorId { get; set; }
        public int? VehicleId { get; set; }
        public string LessonType { get; set; }
        public DateTime BookingDate { get; set; }
        public TimeSpan StartTime { get; set; }
        public TimeSpan EndTime { get; set; }
        public string Status { get; set; }
        public string SkillRating { get; set; }
        public string Feedback { get; set; }
        public DateTime? CreatedAt { get; set; }

        public string StudentName { get; set; }

        public string InstructorName { get; set; }

        public string RegistrationNumber { get; set; }

        public string DateLabel
        {
            get
            {
                return BookingDate.ToString("dd MMM yyyy");
            }
        }

        public string TimeLabel
        {
            get
            {
                return StartTime.ToString(@"hh\:mm") +
                    " - " +
                    EndTime.ToString(@"hh\:mm");
            }
        }

        public string VehicleLabel
        {
            get
            {
                return string.IsNullOrWhiteSpace(
                    RegistrationNumber)
                    ? "—"
                    : RegistrationNumber;
            }
        }
    }
}
