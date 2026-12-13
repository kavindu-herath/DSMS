using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class BookingsView : UserControl
    {

        private readonly List<Booking> bookings = new List<Booking>();
        private bool bookingDataLoaded;
        private bool initialized;
        private readonly InstructorService instructorService = new InstructorService();
        private readonly VehicleService vehicleService = new VehicleService();

        private readonly BookingService bookingService = new BookingService();


        private static readonly TimeSpan SchoolOpeningTime = TimeSpan.FromHours(8);
        private static readonly TimeSpan SchoolClosingTime = TimeSpan.FromHours(17);
        private static readonly TimeSpan LessonDuration = TimeSpan.FromHours(1);
        private static readonly string[] ShortDays = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
        private static readonly string[] FullDays = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        public BookingsView()
        {
            InitializeComponent();
        }

        private bool CanManageBookings()
        {
            if (Session.CurrentUser == null) return false;
            string role = Session.CurrentUser.GetRole();
            return role == "Admin" || role == "Receptionist";
        }

        private void UserControl_Loaded(
    object sender, RoutedEventArgs e)
        {
            if (!CanManageBookings())
            {
                IsEnabled = false;
                bookings.Clear();
                bookingDataLoaded = false;
                dgBookings.ItemsSource = null;
                return;
            }

            if (initialized)
            {
                LoadBookings();
                return;
            }

            DateTime today = DateTime.Today;

            cmbTypeFilter.ItemsSource =
                new[] { "All types", "Theory", "Practical" };

            cmbTypeFilter.SelectedIndex = 0;

            cmbStatusFilter.ItemsSource =
                new[]
                {
            "All statuses",
            "Scheduled",
            "Completed",
            "Cancelled",
            "Absent"
                };

            cmbStatusFilter.SelectedIndex = 0;

            cmbEnrollment.ItemsSource = null;

            cmbLessonType.ItemsSource =
                new[] { "Theory", "Practical" };

            cmbTime.ItemsSource = null;
            cmbTime.IsEnabled = false;

            dpBookingDate.DisplayDateStart = today;

            initialized = true;
            btnRefresh.IsEnabled = true;

            LoadBookings();
        }

        private void Refresh_Click( object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings())
            {
                return;
            }

            Editor.Visibility = Visibility.Collapsed;

            LoadBookings();
        }

        private void LoadBookings()
        {
            bookingDataLoaded = false;

            btnNew.IsEnabled = false;
            Editor.Visibility = Visibility.Collapsed;

            bookings.Clear();

            dgBookings.ItemsSource = null;

            try
            {
                bookings.AddRange(
                    bookingService.GetAllBookings());

                bookingDataLoaded = true;

                txtTotal.Text =
                    bookings.Count.ToString("D2");

                txtScheduled.Text =
                    bookings.Count(
                        b => b.Status == "Scheduled")
                        .ToString("D2");

                txtCompleted.Text =
                    bookings.Count(
                        b => b.Status == "Completed")
                        .ToString("D2");

                txtOther.Text =
                    bookings.Count(
                        b => b.Status == "Cancelled" ||
                             b.Status == "Absent")
                        .ToString("D2");

                btnNew.IsEnabled = true;

                ApplyFilters();
            }

            catch (Exception ex)
            {
                LogBookingOptionsError(
                    "Load bookings", ex);

                bookingDataLoaded = false;

                btnNew.IsEnabled = false;
                Editor.Visibility = Visibility.Collapsed;

                bookings.Clear();

                dgBookings.ItemsSource = null;

                txtTotal.Text = "—";
                txtScheduled.Text = "—";
                txtCompleted.Text = "—";
                txtOther.Text = "—";

                txtResults.Text = "Unable to load booking records. Use Refresh / Retry.";

                MessageBox.Show(
                    "Unable to load bookings. " +
                    "Check the database connection and select Refresh / Retry.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized) ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (!CanManageBookings() ||
                !bookingDataLoaded)
            {
                return;
            }

            string search = txtSearch.Text.Trim();

            string type =
                cmbTypeFilter.SelectedItem as string
                ?? "All types";

            string status =
                cmbStatusFilter.SelectedItem as string
                ?? "All statuses";

            DateTime? date = dpFilter.SelectedDate;

            var filtered = bookings.Where(b =>

                (
                    (b.StudentName ?? "").IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0

                    ||

                    (b.InstructorName ?? "").IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0
                )

                &&

                (type == "All types" ||
                 b.LessonType == type)

                &&

                (status == "All statuses" ||
                 b.Status == status)

                &&

                (!date.HasValue ||
                 b.BookingDate.Date == date.Value.Date)

            ).ToList();

            dgBookings.ItemsSource = filtered;

            txtResults.Text =
                filtered.Count + " booking record(s)";
        }

        private void ClearDate_Click(object sender, RoutedEventArgs e)
        {
            if (CanManageBookings()) dpFilter.SelectedDate = null;
        }

        private static void LogBookingOptionsError(string operation, Exception ex)
        {
            
            MySqlException mysqlError = ex as MySqlException;
            if (mysqlError != null)
                Trace.TraceError("Booking options: {0}; type={1}; MySQL error={2}; HResult={3}",
                    operation, mysqlError.GetType().FullName, mysqlError.Number, mysqlError.HResult);
            else
                Trace.TraceError("Booking options: {0}; type={1}; HResult={2}",
                    operation, ex.GetType().FullName, ex.HResult);
        }

        private bool LoadInstructors()
        {
            if (!CanManageBookings()) return false;
            try
            {
                var instructors = instructorService.GetAllInstructors()
                    .Where(i => i.Status == "Active")
                    .OrderBy(i => i.FullName).ToList();
                cmbInstructor.DisplayMemberPath = "FullName";
                cmbInstructor.SelectedValuePath = "InstructorId";
                cmbInstructor.ItemsSource = instructors;
                return true;
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Load instructors", ex);
                cmbInstructor.ItemsSource = null;
                LoadAvailableTimeSlots();
                MessageBox.Show(
                    "Unable to load instructors. Check the database connection or contact the administrator.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private bool LoadEnrollments()
        {
            if (!CanManageBookings())
            {
                return false;
            }

            cmbEnrollment.ItemsSource = null;
            cmbEnrollment.SelectedIndex = -1;

            try
            {
                var enrollments =
                    bookingService.GetActiveEnrollments();

                cmbEnrollment.SelectedValuePath =
                    "EnrollmentId";

                cmbEnrollment.ItemsSource = enrollments;

                if (enrollments.Count == 0)
                {
                    Warn("No active enrollments are available.");
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                LogBookingOptionsError(
                    "Load enrollments", ex);

                cmbEnrollment.ItemsSource = null;

                MessageBox.Show(
                    "Unable to load active enrollments.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return false;
            }
        }

        private void ClearVehicleOptions()
        {
            cmbVehicle.SelectedIndex = -1;
            cmbVehicle.ItemsSource = null;
            cmbVehicle.IsEnabled = false;
        }

        private void LoadVehicles()
        {
            ClearVehicleOptions();
            if (!CanManageBookings()) return;
            try
            {
                var vehicles = vehicleService.GetAllVehicles()
                    .Where(v => v.Status == "Available")
                    .OrderBy(v => v.RegistrationNumber).ToList();
                cmbVehicle.DisplayMemberPath = "RegistrationNumber";
                cmbVehicle.SelectedValuePath = "VehicleId";
                cmbVehicle.ItemsSource = vehicles;
                cmbVehicle.IsEnabled = vehicles.Count > 0;
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Load vehicles", ex);
                ClearVehicleOptions();
                MessageBox.Show(
                    "Unable to load vehicles. Practical previews require a vehicle. Theory previews remain available. Select Theory and then Practical to retry.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            Editor.Visibility = Visibility.Collapsed;
            ClearVehicleOptions();
            if (!LoadEnrollments()) return;
            if (!LoadInstructors()) return;

            cmbEnrollment.SelectedIndex = -1;
            cmbInstructor.SelectedIndex = -1;
            cmbVehicle.SelectedIndex = -1;
            cmbLessonType.SelectedIndex = 0;
            UpdateVehicleField();
            dpBookingDate.DisplayDateStart = DateTime.Today;
            dpBookingDate.SelectedDate = DateTime.Today.AddDays(1);
            LoadAvailableTimeSlots();
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
        }

        private void LessonType_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (initialized && CanManageBookings()) UpdateVehicleField();
        }

        private void UpdateVehicleField()
        {
            bool practical = (cmbLessonType.SelectedItem as string) == "Practical";
            VehicleFields.Visibility = practical ? Visibility.Visible : Visibility.Collapsed;
            if (practical)
                LoadVehicles();
            else
                ClearVehicleOptions();
        }

        
        private static int GetDayIndex(string value)
        {
            string day = (value ?? string.Empty).Trim();
            int index = Array.FindIndex(ShortDays, d => string.Equals(d, day, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                index = Array.FindIndex(FullDays, d => string.Equals(d, day, StringComparison.OrdinalIgnoreCase));
            return index;
        }

        private static bool IsInstructorWorkingDay(Instructor instructor, DateTime date)
        {
            if (instructor == null) return false;
            int selectedDay = ((int)date.DayOfWeek + 6) % 7;
            string raw = (instructor.WorkingDays ?? string.Empty).Replace('–', '-').Replace('—', '-');
            foreach (string part in raw.Split(','))
            {
                string[] range = part.Trim().Split('-');
                int first = GetDayIndex(range[0]);
                if (first < 0) continue;
                if (range.Length == 1 && first == selectedDay) return true;
                if (range.Length != 2) continue;
                int last = GetDayIndex(range[1]);
                if (last >= first && selectedDay >= first && selectedDay <= last) return true;
            }
            return false;
        }

        private static string GetAvailabilityError(Instructor instructor, DateTime lessonStart, DateTime now)
        {
            if (instructor == null || instructor.Status != "Active") return "Select an active instructor.";
            if (lessonStart <= now) return "Select a future lesson time.";
            if (!IsInstructorWorkingDay(instructor, lessonStart.Date)) return "The instructor does not work on this day.";
            TimeSpan start = lessonStart.TimeOfDay;
            TimeSpan end = start.Add(LessonDuration);
            if (start < SchoolOpeningTime || end > SchoolClosingTime) return "The lesson is outside school operating hours.";
            if (start < instructor.StartTime || end > instructor.EndTime) return "The lesson is outside the instructor's working hours.";
            if ((start - SchoolOpeningTime).Ticks % LessonDuration.Ticks != 0) return "Select a valid one-hour lesson slot.";
            return null;
        }

        private bool ValidateInstructorAvailability(Instructor instructor, DateTime lessonStart)
        {
            string error = GetAvailabilityError(instructor, lessonStart, DateTime.Now);
            if (error == null) return true;
            Warn(error);
            return false;
        }

        private void BookingSchedule_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            LoadAvailableTimeSlots();
        }

        private void LoadAvailableTimeSlots()
        {
            cmbTime.ItemsSource = null;
            cmbTime.SelectedIndex = -1;
            cmbTime.IsEnabled = false;
            txtSlotNotice.Text = "Select an instructor and date to see possible time slots.";
            if (!initialized || !CanManageBookings()) return;

            Instructor instructor = cmbInstructor.SelectedItem as Instructor;
            if (instructor == null || instructor.Status != "Active" || !dpBookingDate.SelectedDate.HasValue) return;
            DateTime date = dpBookingDate.SelectedDate.Value.Date;
            Enrollment enrollment = cmbEnrollment.SelectedItem as Enrollment;

            if (enrollment != null &&
                date < enrollment.EnrollmentDate.Date)
            {
                txtSlotNotice.Text =
                    "The lesson date cannot be before " +
                    "the enrollment date.";

                return;
            }
            DateTime now = DateTime.Now;
            List<PreviewSlot> slots = new List<PreviewSlot>();
            for (TimeSpan start = SchoolOpeningTime; start.Add(LessonDuration) <= SchoolClosingTime; start = start.Add(LessonDuration))
            {
                if (GetAvailabilityError(instructor, date.Add(start), now) == null)
                    slots.Add(new PreviewSlot { Hour = start.Hours });
            }
            cmbTime.ItemsSource = slots;
            cmbTime.IsEnabled = slots.Count > 0;
            txtSlotNotice.Text = slots.Count > 0
                ? "Possible slots based on working hours only; booking conflicts are not checked."
                : "No future one-hour slots within working days and school operating hours for this date.";
        }

        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            string type = cmbLessonType.SelectedItem as string;
            Enrollment enrollment = cmbEnrollment.SelectedItem as Enrollment;
            PreviewSlot slot = cmbTime.SelectedItem as PreviewSlot;
            Instructor instructor = cmbInstructor.SelectedItem as Instructor;
            Vehicle vehicle = cmbVehicle.SelectedItem as Vehicle;

            if (enrollment == null || instructor == null ||
    !dpBookingDate.SelectedDate.HasValue ||
    slot == null ||
    (type != "Theory" && type != "Practical"))
            {
                Warn("Complete all required booking details.");
                return;
            }

            if (enrollment.Status != "Active")
            {
                Warn("Select an active enrollment.");
                return;
            }

            if (dpBookingDate.SelectedDate.Value.Date <
                enrollment.EnrollmentDate.Date)
            {
                Warn(
                    "The lesson date cannot be before " +
                    "the enrollment date.");

                return;
            }


            if (string.IsNullOrWhiteSpace(instructor.VehicleCategory) || string.IsNullOrWhiteSpace(enrollment.VehicleCategory) || !string.Equals(
                    instructor.VehicleCategory.Trim(),
                    enrollment.VehicleCategory.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                Warn(
                    "The selected instructor is not eligible " +
                    "for the enrollment vehicle category.");

                return;
            }


            if (type == "Practical")
            {
                if (vehicle == null)
                {
                    Warn(cmbVehicle.IsEnabled
                        ? "Select a vehicle for a practical lesson."
                        : "No vehicle options are available. Select Theory or retry by switching back to Practical.");

                    return;
                }

                if (vehicle.Status != "Available")
                {
                    Warn("The selected vehicle is unavailable.");
                    return;
                }

                if (string.IsNullOrWhiteSpace(enrollment.VehicleCategory) ||
                    string.IsNullOrWhiteSpace(vehicle.VehicleCategory) ||
                    !string.Equals(
                        enrollment.VehicleCategory.Trim(),
                        vehicle.VehicleCategory.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    Warn(
                        "The selected vehicle category does not match " +
                        "the enrollment category.");

                    return;
                }

                if (string.IsNullOrWhiteSpace(enrollment.Transmission) ||
                    string.IsNullOrWhiteSpace(vehicle.Transmission) ||
                    !string.Equals(
                        enrollment.Transmission.Trim(),
                        vehicle.Transmission.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    Warn(
                        "The selected vehicle transmission does not match " +
                        "the enrollment transmission.");

                    return;
                }
            }

            DateTime start = dpBookingDate.SelectedDate.Value.Date.AddHours(slot.Hour);
            if (!ValidateInstructorAvailability(instructor, start))
            {
                LoadAvailableTimeSlots();
                return;
            }

            int remainingLessons;

            try
            {
                remainingLessons =
                    bookingService.GetRemainingLessons(
                        enrollment.EnrollmentId,
                        type);
            }
            catch (Exception ex)
            {
                LogBookingOptionsError(
                    "Check remaining lessons", ex);

                Warn(
                    "Unable to verify remaining lessons. " +
                    "Check the enrollment and database connection.");

                return;
            }

            if (remainingLessons <= 0)
            {
                Warn(
                    "No remaining " +
                    type.ToLowerInvariant() +
                    " lessons are available for this enrollment.");

                return;
            }

            try
            {
                bool instructorConflict =
                    bookingService.HasInstructorConflict(
                        instructor.InstructorId,
                        start.Date,
                        start.TimeOfDay,
                        start.Add(LessonDuration).TimeOfDay);

                if (instructorConflict)
                {
                    Warn(
                        "The selected instructor already has " +
                        "a booking during this time slot.");

                    return;
                }
            }
            catch (Exception ex)
            {
                LogBookingOptionsError(
                    "Check instructor booking conflict", ex);

                Warn(
                    "Unable to verify instructor availability. " +
                    "Check the database connection.");

                return;
            }

            if (type == "Practical")
            {
                try
                {
                    bool vehicleConflict =
                        bookingService.HasVehicleConflict(
                            vehicle.VehicleId,
                            start.Date,
                            start.TimeOfDay,
                            start.Add(LessonDuration).TimeOfDay);

                    if (vehicleConflict)
                    {
                        Warn(
                            "The selected vehicle already has " +
                            "a booking during this time slot.");

                        return;
                    }
                }
                catch (Exception ex)
                {
                    LogBookingOptionsError(
                        "Check vehicle booking conflict", ex);

                    Warn(
                        "Unable to verify vehicle availability. " +
                        "Check the database connection.");

                    return;
                }
            }

            try
            {
                bool studentConflict =
                    bookingService.HasStudentConflict(
                        enrollment.StudentId,
                        start.Date,
                        start.TimeOfDay,
                        start.Add(LessonDuration).TimeOfDay);

                if (studentConflict)
                {
                    Warn(
                        "The selected student already has " +
                        "a booking during this time slot.");

                    return;
                }
            }
            catch (Exception ex)
            {
                LogBookingOptionsError(
                    "Check student booking conflict", ex);

                Warn(
                    "Unable to verify student availability. " +
                    "Check the database connection.");

                return;
            }


            string vehicleDetails = type == "Practical" ? vehicle.RegistrationNumber + " - " + vehicle.Transmission : "Not required";
            MessageBox.Show(
                "Preview only - No booking was saved.\n\n" +
                "Enrollment ID: " +
enrollment.EnrollmentId + "\n" +

"Student: " +
enrollment.StudentName + "\n" +

"Package: " +
enrollment.PackageName + "\n" +

"Vehicle Category: " +
enrollment.VehicleCategory + "\n" +

"Transmission: " +
enrollment.Transmission + "\n" +
                "Lesson Type: " + type + "\n" +
                "Remaining Lessons: " + remainingLessons + "\n" +
                "Instructor: " + instructor.FullName + "\n" +
                "Date: " + start.ToString("dd MMM yyyy") + "\n" +
                "Time: " + slot + "\n" +
                "Vehicle: " + vehicleDetails +
                "\n\nPreview validations passed. Availability must be checked again before saving.",
                "Booking Preview", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Editor.Visibility = Visibility.Collapsed;
        }

        private void Warn(string message)
        {
            MessageBox.Show(message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
        }


        public class PreviewSlot
        {
            public int Hour { get; set; }
            public override string ToString()
            {
                return Hour.ToString("D2") + ":00 - " + (Hour + 1).ToString("D2") + ":00";
            }
        }
    }
}
