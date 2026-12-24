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
        private Booking rescheduleBooking;
        private Instructor rescheduleInstructor;
        private readonly InstructorService instructorService = new InstructorService();
        private readonly VehicleService vehicleService = new VehicleService();
        private readonly BookingService bookingService = new BookingService();

        private static readonly TimeSpan SchoolOpeningTime = TimeSpan.FromHours(8);
        private static readonly TimeSpan SchoolClosingTime = TimeSpan.FromHours(17);
        private static readonly TimeSpan LessonDuration = TimeSpan.FromHours(1);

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

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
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
            cmbTypeFilter.ItemsSource = new[] { "All types", "Theory", "Practical" };
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.ItemsSource = new[]
            {
                "All statuses", "Scheduled", "Completed", "Cancelled", "Absent"
            };
            cmbStatusFilter.SelectedIndex = 0;
            cmbEnrollment.ItemsSource = null;
            cmbLessonType.ItemsSource = new[] { "Theory", "Practical" };
            cmbTime.ItemsSource = null;
            cmbTime.IsEnabled = false;
            dpBookingDate.DisplayDateStart = today;
            initialized = true;
            btnRefresh.IsEnabled = true;
            LoadBookings();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            LoadBookings();
        }

        private void RequireBookingRefresh()
        {
            bookingDataLoaded = false;
            btnNew.IsEnabled = false;
            btnSaveBooking.IsEnabled = false;
            btnReschedule.IsEnabled = false;
            btnCancelBooking.IsEnabled = false;
            btnConfirmReschedule.IsEnabled = false;
            Editor.Visibility = Visibility.Collapsed;
            CloseRescheduleEditor();
            bookings.Clear();
            dgBookings.ItemsSource = null;
            txtTotal.Text = "—";
            txtScheduled.Text = "—";
            txtCompleted.Text = "—";
            txtOther.Text = "—";
            txtResults.Text = "Refresh / Retry to load booking records.";
        }

        private void LoadBookings()
        {
            RequireBookingRefresh();

            try
            {
                bookings.AddRange(bookingService.GetAllBookings());
                bookingDataLoaded = true;
                txtTotal.Text = bookings.Count.ToString("D2");
                txtScheduled.Text = bookings.Count(b => b.Status == "Scheduled").ToString("D2");
                txtCompleted.Text = bookings.Count(b => b.Status == "Completed").ToString("D2");
                txtOther.Text = bookings.Count(b => b.Status == "Cancelled" || b.Status == "Absent").ToString("D2");
                ApplyFilters();
                btnNew.IsEnabled = true;
                btnSaveBooking.IsEnabled = true;
            }
            catch (Exception ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Load bookings", ex);
                MessageBox.Show(
                    "Unable to load bookings. Check the database connection and select Refresh / Retry.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized) ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (!CanManageBookings() || !bookingDataLoaded) return;

            string search = txtSearch.Text.Trim();
            string type = cmbTypeFilter.SelectedItem as string ?? "All types";
            string status = cmbStatusFilter.SelectedItem as string ?? "All statuses";
            DateTime? date = dpFilter.SelectedDate;

            var filtered = bookings.Where(b =>
                ((b.StudentName ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (b.InstructorName ?? "").IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (type == "All types" || b.LessonType == type) &&
                (status == "All statuses" || b.Status == status) &&
                (!date.HasValue || b.BookingDate.Date == date.Value.Date)).ToList();

            dgBookings.ItemsSource = filtered;
            txtResults.Text = filtered.Count + " booking record(s)";
        }

        private void ClearDate_Click(object sender, RoutedEventArgs e)
        {
            if (CanManageBookings()) dpFilter.SelectedDate = null;
        }

        private static void LogBookingOptionsError(string operation, Exception ex)
        {
            try
            {
                if (ex == null) return;
                MySqlException mysqlError = ex as MySqlException;
                if (mysqlError != null)
                {
                    Trace.TraceError("Booking options: {0}; type={1}; MySQL error={2}; HResult={3}",
                        operation, mysqlError.GetType().FullName, mysqlError.Number, mysqlError.HResult);
                }
                else
                {
                    Trace.TraceError("Booking options: {0}; type={1}; HResult={2}",
                        operation, ex.GetType().FullName, ex.HResult);
                }
            }
            catch
            {
                // Logging must not interrupt database error recovery.
            }
        }

        private bool LoadInstructors()
        {
            if (!CanManageBookings()) return false;
            try
            {
                var instructors = instructorService.GetAllInstructors()
                    .Where(i => i.Status == "Active").OrderBy(i => i.FullName).ToList();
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
                MessageBox.Show("Unable to load instructors. Check the database connection or contact the administrator.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        private bool LoadEnrollments()
        {
            if (!CanManageBookings()) return false;
            cmbEnrollment.ItemsSource = null;
            cmbEnrollment.SelectedIndex = -1;
            try
            {
                var enrollments = bookingService.GetActiveEnrollments();
                cmbEnrollment.SelectedValuePath = "EnrollmentId";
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
                LogBookingOptionsError("Load enrollments", ex);
                cmbEnrollment.ItemsSource = null;
                MessageBox.Show("Unable to load active enrollments.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    .Where(v => v.Status == "Available").OrderBy(v => v.RegistrationNumber).ToList();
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
                    "Unable to load vehicles. Practical bookings require a vehicle. Theory bookings remain available. Select Theory and then Practical to retry.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !bookingDataLoaded || !CanManageBookings()) return;
            Editor.Visibility = Visibility.Collapsed;
            ClearVehicleOptions();
            CloseRescheduleEditor();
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
            if (practical) LoadVehicles();
            else ClearVehicleOptions();
        }

        private static string GetAvailabilityError(Instructor instructor, DateTime lessonStart, DateTime now)
        {
            return BookingService.GetAvailabilityError(instructor, lessonStart, now);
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
            if (enrollment != null && date < enrollment.EnrollmentDate.Date)
            {
                txtSlotNotice.Text = "The lesson date cannot be before the enrollment date.";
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
                ? "Possible slots based on working hours. Booking conflicts will be checked before saving."
                : "No future one-hour slots within working days and school operating hours for this date.";
        }

        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !bookingDataLoaded || !CanManageBookings()) return;
            string type = cmbLessonType.SelectedItem as string;
            Enrollment enrollment = cmbEnrollment.SelectedItem as Enrollment;
            PreviewSlot slot = cmbTime.SelectedItem as PreviewSlot;
            Instructor instructor = cmbInstructor.SelectedItem as Instructor;
            Vehicle vehicle = cmbVehicle.SelectedItem as Vehicle;

            if (enrollment == null || instructor == null || !dpBookingDate.SelectedDate.HasValue ||
                slot == null || (type != "Theory" && type != "Practical"))
            {
                Warn("Complete all required booking details.");
                return;
            }
            if (enrollment.Status != "Active")
            {
                Warn("Select an active enrollment.");
                return;
            }
            if (dpBookingDate.SelectedDate.Value.Date < enrollment.EnrollmentDate.Date)
            {
                Warn("The lesson date cannot be before the enrollment date.");
                return;
            }
            if (string.IsNullOrWhiteSpace(instructor.VehicleCategory) ||
                string.IsNullOrWhiteSpace(enrollment.VehicleCategory) ||
                !string.Equals(instructor.VehicleCategory.Trim(), enrollment.VehicleCategory.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                Warn("The selected instructor is not eligible for the enrollment vehicle category.");
                return;
            }
            if (type == "Practical")
            {
                if (vehicle == null)
                {
                    Warn(cmbVehicle.IsEnabled ? "Select a vehicle for a practical lesson."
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
                    !string.Equals(enrollment.VehicleCategory.Trim(), vehicle.VehicleCategory.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    Warn("The selected vehicle category does not match the enrollment category.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(enrollment.Transmission) ||
                    string.IsNullOrWhiteSpace(vehicle.Transmission) ||
                    !string.Equals(enrollment.Transmission.Trim(), vehicle.Transmission.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    Warn("The selected vehicle transmission does not match the enrollment transmission.");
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
                remainingLessons = bookingService.GetRemainingLessons(enrollment.EnrollmentId, type);
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Check remaining lessons", ex);
                Warn("Unable to verify remaining lessons. Check the enrollment and database connection.");
                return;
            }
            if (remainingLessons <= 0)
            {
                Warn("No remaining " + type.ToLowerInvariant() + " lessons are available for this enrollment.");
                return;
            }
            try
            {
                bool instructorConflict = bookingService.HasInstructorConflict(
                    instructor.InstructorId, start.Date, start.TimeOfDay, start.Add(LessonDuration).TimeOfDay);
                if (instructorConflict)
                {
                    Warn("The selected instructor already has a booking during this time slot.");
                    return;
                }
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Check instructor booking conflict", ex);
                Warn("Unable to verify instructor availability. Check the database connection.");
                return;
            }
            if (type == "Practical")
            {
                try
                {
                    bool vehicleConflict = bookingService.HasVehicleConflict(
                        vehicle.VehicleId, start.Date, start.TimeOfDay, start.Add(LessonDuration).TimeOfDay);
                    if (vehicleConflict)
                    {
                        Warn("The selected vehicle already has a booking during this time slot.");
                        return;
                    }
                }
                catch (Exception ex)
                {
                    LogBookingOptionsError("Check vehicle booking conflict", ex);
                    Warn("Unable to verify vehicle availability. Check the database connection.");
                    return;
                }
            }
            try
            {
                bool studentConflict = bookingService.HasStudentConflict(
                    enrollment.StudentId, start.Date, start.TimeOfDay, start.Add(LessonDuration).TimeOfDay);
                if (studentConflict)
                {
                    Warn("The selected student already has a booking during this time slot.");
                    return;
                }
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Check student booking conflict", ex);
                Warn("Unable to verify student availability. Check the database connection.");
                return;
            }

            string vehicleDetails = type == "Practical"
                ? vehicle.RegistrationNumber + " - " + vehicle.Transmission : "Not required";
            MessageBoxResult confirmation = MessageBox.Show(
                "Confirm the following booking:\n\n" +
                "Student: " + enrollment.StudentName + "\n" +
                "Instructor: " + instructor.FullName + "\n" +
                "Lesson Type: " + type + "\n" +
                "Date: " + start.ToString("dd MMM yyyy") + "\n" +
                "Time: " + slot + "\n" +
                "Vehicle: " + vehicleDetails + "\n\n" +
                "Do you want to save this booking?",
                "Confirm Booking", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (confirmation != MessageBoxResult.Yes) return;

            int bookingId;
            btnSaveBooking.IsEnabled = false;
            try
            {
                bookingId = bookingService.CreateBooking(enrollment.EnrollmentId, instructor.InstructorId,
                    type == "Practical" ? (int?)vehicle.VehicleId : null, type, start);
            }
            catch (InvalidOperationException ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Save booking", ex);
                Warn(ex.Message + "\n\nRefresh / Retry and verify booking records before retrying.");
                return;
            }
            catch (Exception ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Save booking", ex);
                Warn("Unable to confirm the booking was saved. Refresh / Retry and verify booking records before retrying.");
                return;
            }

            Editor.Visibility = Visibility.Collapsed;
            MessageBox.Show("Booking saved successfully!\n\nBooking ID: " + bookingId,
                "Booking Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            LoadBookings();
        }

        private bool CanRescheduleBooking(Booking booking)
        {
            return booking != null && booking.Status == "Scheduled" &&
                booking.BookingDate.Date.Add(booking.StartTime) > DateTime.Now;
        }

        private void BookingSelection_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (btnReschedule == null || btnCancelBooking == null) return;

            Booking booking = dgBookings.SelectedItem as Booking;

            bool canModify = initialized && bookingDataLoaded &&
                CanManageBookings() && CanRescheduleBooking(booking);

            btnReschedule.IsEnabled = canModify;
            btnCancelBooking.IsEnabled = canModify;

            CloseRescheduleEditor();

            if (AttendanceEditor != null)
            {
                bool showAttendance = initialized &&
                        bookingDataLoaded &&
                        Session.CurrentUser != null &&
                        Session.CurrentUser.GetRole() == "Receptionist" &&
                        booking != null &&
                        booking.Status == "Scheduled";

                AttendanceEditor.Visibility = showAttendance
                    ? Visibility.Visible
                    : Visibility.Collapsed;

                if (showAttendance)
                {
                    txtAttendanceBooking.Text =
                        "Booking ID: " + booking.BookingId +
                        " | Student: " + booking.StudentName;

                    cmbAttendanceStatus.SelectedIndex = -1;
                    cmbSkillRating.SelectedIndex = -1;
                    txtAttendanceFeedback.Clear();
                }
            }
        }

        private void Reschedule_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !bookingDataLoaded || !CanManageBookings()) return;
            Booking booking = dgBookings.SelectedItem as Booking;
            if (!CanRescheduleBooking(booking))
            {
                Warn("Select a future scheduled booking.");
                return;
            }
            Instructor instructor;
            try
            {
                instructor = instructorService.GetAllInstructors().FirstOrDefault(i =>
                    i.InstructorId == booking.InstructorId && i.Status == "Active");
            }
            catch (Exception ex)
            {
                LogBookingOptionsError("Load reschedule instructor", ex);
                Warn("Unable to load instructor details.");
                return;
            }
            if (instructor == null)
            {
                Warn("The assigned instructor is unavailable.");
                return;
            }
            Editor.Visibility = Visibility.Collapsed;
            rescheduleBooking = booking;
            rescheduleInstructor = instructor;
            txtRescheduleDetails.Text = "Booking ID: " + booking.BookingId + "\n" +
                "Student: " + booking.StudentName + "\n" +
                "Instructor: " + booking.InstructorName + "\n" +
                "Current schedule: " + booking.DateLabel + " | " + booking.TimeLabel;
            dpRescheduleDate.DisplayDateStart = DateTime.Today;
            dpRescheduleDate.SelectedDate = booking.BookingDate.Date;
            LoadRescheduleSlots();
            RescheduleEditor.Visibility = Visibility.Visible;
            RescheduleEditor.BringIntoView();
        }

        private void RescheduleDate_Changed(object sender, SelectionChangedEventArgs e)
        {
            LoadRescheduleSlots();
        }

        private void LoadRescheduleSlots()
        {
            if (cmbRescheduleTime == null || btnConfirmReschedule == null || txtRescheduleNotice == null) return;
            cmbRescheduleTime.ItemsSource = null;
            cmbRescheduleTime.SelectedIndex = -1;
            cmbRescheduleTime.IsEnabled = false;
            btnConfirmReschedule.IsEnabled = false;
            if (!bookingDataLoaded || rescheduleBooking == null || rescheduleInstructor == null ||
                !dpRescheduleDate.SelectedDate.HasValue) return;
            DateTime date = dpRescheduleDate.SelectedDate.Value.Date;
            DateTime oldStart = rescheduleBooking.BookingDate.Date.Add(rescheduleBooking.StartTime);
            DateTime now = DateTime.Now;
            List<PreviewSlot> slots = new List<PreviewSlot>();
            for (TimeSpan time = SchoolOpeningTime; time.Add(LessonDuration) <= SchoolClosingTime; time = time.Add(LessonDuration))
            {
                DateTime newStart = date.Add(time);
                if (newStart == oldStart) continue;
                if (GetAvailabilityError(rescheduleInstructor, newStart, now) == null)
                    slots.Add(new PreviewSlot { Hour = time.Hours });
            }
            cmbRescheduleTime.ItemsSource = slots;
            cmbRescheduleTime.IsEnabled = slots.Count > 0;
            btnConfirmReschedule.IsEnabled = slots.Count > 0;
            txtRescheduleNotice.Text = slots.Count > 0
                ? "Possible time slots. Booking conflicts will be checked before saving."
                : "No alternative time slots available.";
        }

        private void SaveReschedule_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings() || !bookingDataLoaded || rescheduleBooking == null) return;
            PreviewSlot slot = cmbRescheduleTime.SelectedItem as PreviewSlot;
            if (!dpRescheduleDate.SelectedDate.HasValue || slot == null)
            {
                Warn("Select a new date and time slot.");
                return;
            }
            DateTime oldStart = rescheduleBooking.BookingDate.Date.Add(rescheduleBooking.StartTime);
            DateTime newStart = dpRescheduleDate.SelectedDate.Value.Date.AddHours(slot.Hour);
            MessageBoxResult confirmation = MessageBox.Show(
                "Change the booking schedule?\n\nCurrent: " + oldStart.ToString("dd MMM yyyy HH:mm") +
                "\nNew: " + newStart.ToString("dd MMM yyyy HH:mm"),
                "Confirm Reschedule", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
            if (confirmation != MessageBoxResult.Yes) return;
            btnConfirmReschedule.IsEnabled = false;
            try
            {
                bookingService.RescheduleBooking(rescheduleBooking.BookingId, oldStart, newStart);
            }
            catch (InvalidOperationException ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Reschedule booking", ex);
                Warn(ex.Message + "\n\nRefresh / Retry and verify booking records before retrying.");
                return;
            }
            catch (Exception ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Reschedule booking", ex);
                Warn("Unable to confirm the schedule was updated. Refresh / Retry and verify booking records before retrying.");
                return;
            }
            CloseRescheduleEditor();
            MessageBox.Show("Booking rescheduled successfully!", "Booking Updated",
                MessageBoxButton.OK, MessageBoxImage.Information);
            LoadBookings();
        }

        private void CloseRescheduleEditor()
        {
            rescheduleBooking = null;
            rescheduleInstructor = null;
            if (btnConfirmReschedule != null) btnConfirmReschedule.IsEnabled = false;
            if (RescheduleEditor != null) RescheduleEditor.Visibility = Visibility.Collapsed;
        }

        private void CloseReschedule_Click(object sender, RoutedEventArgs e)
        {
            CloseRescheduleEditor();
        }

        private void CancelBooking_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !bookingDataLoaded || !CanManageBookings()) return;
            Booking booking = dgBookings.SelectedItem as Booking;
            if (!CanRescheduleBooking(booking))
            {
                Warn("Select a future scheduled booking.");
                return;
            }
            DateTime expectedStart = booking.BookingDate.Date.Add(booking.StartTime);
            MessageBoxResult confirmation = MessageBox.Show(
                "Are you sure you want to cancel this booking?\n\n" +
                "Booking ID: " + booking.BookingId + "\n" +
                "Student: " + booking.StudentName + "\n" +
                "Instructor: " + booking.InstructorName + "\n" +
                "Lesson Type: " + booking.LessonType + "\n" +
                "Date: " + booking.DateLabel + "\n" +
                "Time: " + booking.TimeLabel + "\n\n" +
                "The booking history will be preserved.",
                "Confirm Cancellation", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirmation != MessageBoxResult.Yes) return;
            btnCancelBooking.IsEnabled = false;
            btnReschedule.IsEnabled = false;
            try
            {
                bookingService.CancelBooking(booking.BookingId, expectedStart);
            }
            catch (InvalidOperationException ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Cancel booking", ex);
                Warn(ex.Message + "\n\nRefresh / Retry and verify booking records before retrying.");
                return;
            }
            catch (Exception ex)
            {
                RequireBookingRefresh();
                LogBookingOptionsError("Cancel booking", ex);
                Warn("Unable to confirm the cancellation. Refresh / Retry and verify booking records before retrying.");
                return;
            }
            CloseRescheduleEditor();
            Editor.Visibility = Visibility.Collapsed;
            MessageBox.Show("Booking cancelled successfully!", "Booking Cancelled",
                MessageBoxButton.OK, MessageBoxImage.Information);
            LoadBookings();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Editor.Visibility = Visibility.Collapsed;
        }

        private void Warn(string message)
        {
            MessageBox.Show(message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        private void AttendanceStatus_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (cmbAttendanceStatus == null || cmbSkillRating == null || btnSaveAttendance == null)
                return;

            ComboBoxItem statusItem = cmbAttendanceStatus.SelectedItem as ComboBoxItem;
            string status = statusItem == null ? null : statusItem.Content.ToString();
            bool isCompleted = status == "Completed";
            bool isValidStatus = isCompleted || status == "Absent";

            cmbSkillRating.IsEnabled = isCompleted;

            if (!isCompleted)
            {
                cmbSkillRating.SelectedIndex = -1;
                txtAttendanceFeedback.Clear();
            }

            Booking booking = dgBookings == null ? null : dgBookings.SelectedItem as Booking;
            bool canSave = initialized && bookingDataLoaded &&
                Session.CurrentUser != null &&
                Session.CurrentUser.GetRole() == "Receptionist" &&
                booking != null && booking.Status == "Scheduled" && isValidStatus;

            btnSaveAttendance.IsEnabled = canSave;
        }

        private void SaveAttendance_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !bookingDataLoaded || Session.CurrentUser == null ||
                Session.CurrentUser.GetRole() != "Receptionist")
            {
                Warn("Only Receptionists can update attendance from this screen.");
                return;
            }

            Booking booking = dgBookings.SelectedItem as Booking;
            if (booking == null || booking.Status != "Scheduled")
            {
                Warn("Please select a scheduled booking first.");
                return;
            }

            ComboBoxItem statusItem = cmbAttendanceStatus.SelectedItem as ComboBoxItem;
            string status = statusItem == null ? null : statusItem.Content.ToString();
            if (status != "Completed" && status != "Absent")
            {
                Warn("Please select Completed or Absent as the attendance status.");
                return;
            }

            string rating = null;
            string feedback = null;
            if (status == "Completed")
            {
                ComboBoxItem ratingItem = cmbSkillRating.SelectedItem as ComboBoxItem;
                if (ratingItem == null)
                {
                    Warn("Please select a skill rating for a completed lesson.");
                    return;
                }

                rating = ratingItem.Content.ToString();
                feedback = txtAttendanceFeedback.Text.Trim();
            }

            string confirmationText = status == "Completed"
                ? "Mark this lesson as Completed?\n\nSkill Rating: " + rating
                : "Mark this student as Absent?\n\nSkill rating and feedback will be cleared.";

            MessageBoxImage confirmationIcon = status == "Absent"
                ? MessageBoxImage.Warning
                : MessageBoxImage.Question;

            if (MessageBox.Show(confirmationText, "Confirm Attendance",
                MessageBoxButton.YesNo, confirmationIcon, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            btnSaveAttendance.IsEnabled = false;
            try
            {
                bookingService.UpdateAttendance(booking.BookingId, status, rating, feedback);

                MessageBox.Show(
                    "Attendance marked as " + status + " successfully.",
                    "Attendance Updated",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                LoadBookings();
            }
            catch (Exception ex)
            {
                try
                {
                    Trace.TraceError("Attendance update failed for booking {0}: {1}",
                        booking.BookingId, ex);
                }
                catch
                {
                    // Logging must not interrupt attendance error handling.
                }

                Warn("Unable to save attendance. Please refresh the bookings and try again. " +
                    "If the problem continues, contact the system administrator.");
            }
            finally
            {
                // Recalculate availability after both success and failure.
                AttendanceStatus_Changed(null, null);
            }
            finally
            {
                AttendanceStatus_Changed(null, null);
            }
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
