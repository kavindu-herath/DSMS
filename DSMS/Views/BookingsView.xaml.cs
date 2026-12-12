using DSMS.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class BookingsView : UserControl
    {
        // Fictional UI preview only. No database IDs or writes are used.
        private readonly List<PreviewBooking> bookings = new List<PreviewBooking>();
        private bool initialized;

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
                dgBookings.ItemsSource = null;
                return;
            }
            if (initialized) return;

            DateTime today = DateTime.Today;
            bookings.Add(new PreviewBooking { Id = 1, Student = "Demo Student A", Instructor = "Demo Instructor A", LessonType = "Theory", Date = today.AddDays(1), TimeLabel = "09:00 - 10:00", Vehicle = "—", Status = "Scheduled" });
            bookings.Add(new PreviewBooking { Id = 2, Student = "Demo Student B", Instructor = "Demo Instructor B", LessonType = "Practical", Date = today.AddDays(1), TimeLabel = "10:00 - 11:00", Vehicle = "DEMO-001", Status = "Scheduled" });
            bookings.Add(new PreviewBooking { Id = 3, Student = "Demo Student C", Instructor = "Demo Instructor A", LessonType = "Theory", Date = today.AddDays(-1), TimeLabel = "09:00 - 10:00", Vehicle = "—", Status = "Completed" });
            bookings.Add(new PreviewBooking { Id = 4, Student = "Demo Student A", Instructor = "Demo Instructor B", LessonType = "Practical", Date = today.AddDays(-2), TimeLabel = "11:00 - 12:00", Vehicle = "DEMO-002", Status = "Cancelled" });
            bookings.Add(new PreviewBooking { Id = 5, Student = "Demo Student B", Instructor = "Demo Instructor A", LessonType = "Theory", Date = today.AddDays(-2), TimeLabel = "14:00 - 15:00", Vehicle = "—", Status = "Absent" });

            cmbTypeFilter.ItemsSource = new[] { "All types", "Theory", "Practical" };
            cmbTypeFilter.SelectedIndex = 0;
            cmbStatusFilter.ItemsSource = new[] { "All statuses", "Scheduled", "Completed", "Cancelled", "Absent" };
            cmbStatusFilter.SelectedIndex = 0;
            cmbEnrollment.ItemsSource = new[] { "Demo Enrollment A - Student A", "Demo Enrollment B - Student B", "Demo Enrollment C - Student C" };
            cmbLessonType.ItemsSource = new[] { "Theory", "Practical" };
            cmbInstructor.ItemsSource = new[] { "Demo Instructor A", "Demo Instructor B" };
            cmbVehicle.ItemsSource = new[] { "DEMO-001 - Automatic", "DEMO-002 - Manual" };
            cmbTime.ItemsSource = Enumerable.Range(8, 9).Select(h => new PreviewSlot { Hour = h }).ToList();
            dpBookingDate.DisplayDateStart = today;

            initialized = true;
            btnNew.IsEnabled = true;
            txtTotal.Text = bookings.Count.ToString("D2");
            txtScheduled.Text = bookings.Count(b => b.Status == "Scheduled").ToString("D2");
            txtCompleted.Text = bookings.Count(b => b.Status == "Completed").ToString("D2");
            txtOther.Text = bookings.Count(b => b.Status == "Cancelled" || b.Status == "Absent").ToString("D2");
            ApplyFilters();
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized) ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (!CanManageBookings()) return;
            string search = txtSearch.Text.Trim();
            string type = cmbTypeFilter.SelectedItem as string ?? "All types";
            string status = cmbStatusFilter.SelectedItem as string ?? "All statuses";
            DateTime? date = dpFilter.SelectedDate;
            var filtered = bookings.Where(b =>
                (b.Student.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 b.Instructor.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (type == "All types" || b.LessonType == type) &&
                (status == "All statuses" || b.Status == status) &&
                (!date.HasValue || b.Date.Date == date.Value.Date)).ToList();
            dgBookings.ItemsSource = filtered;
            txtResults.Text = filtered.Count + " preview record(s)";
        }

        private void ClearDate_Click(object sender, RoutedEventArgs e)
        {
            dpFilter.SelectedDate = null;
        }

        private void New_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            cmbEnrollment.SelectedIndex = -1;
            cmbInstructor.SelectedIndex = -1;
            cmbVehicle.SelectedIndex = -1;
            cmbLessonType.SelectedIndex = 0;
            UpdateVehicleField();
            dpBookingDate.SelectedDate = DateTime.Today.AddDays(1);
            cmbTime.SelectedIndex = -1;
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
        }

        private void LessonType_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (initialized) UpdateVehicleField();
        }

        private void UpdateVehicleField()
        {
            bool practical = (cmbLessonType.SelectedItem as string) == "Practical";
            VehicleFields.Visibility = practical ? Visibility.Visible : Visibility.Collapsed;
            if (!practical) cmbVehicle.SelectedIndex = -1;
        }

        private void Preview_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || !CanManageBookings()) return;
            string type = cmbLessonType.SelectedItem as string;
            PreviewSlot slot = cmbTime.SelectedItem as PreviewSlot;
            if (cmbEnrollment.SelectedItem == null || cmbInstructor.SelectedItem == null ||
                (type != "Theory" && type != "Practical") || !dpBookingDate.SelectedDate.HasValue || slot == null)
            {
                Warn("Select an enrollment, instructor, lesson type, date and time.");
                return;
            }
            if (type == "Practical" && cmbVehicle.SelectedItem == null)
            {
                Warn("Select a vehicle for a practical lesson.");
                return;
            }
            DateTime start = dpBookingDate.SelectedDate.Value.Date.AddHours(slot.Hour);
            if (start <= DateTime.Now)
            {
                Warn("Select a future lesson time.");
                return;
            }
            MessageBox.Show("Preview only — no booking was saved.\n\n" +
                cmbEnrollment.SelectedItem + "\n" + type + " lesson\n" +
                cmbInstructor.SelectedItem + "\n" +
                start.ToString("dd MMM yyyy") + " | " + slot + "\nVehicle: " +
                (type == "Practical" ? Convert.ToString(cmbVehicle.SelectedItem) : "Not required") +
                "\n\nActual availability and eligibility are not verified.",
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

        // UI-only data shapes; the production Booking model will follow the agreed schema.
        public class PreviewBooking
        {
            public int Id { get; set; }
            public string Student { get; set; }
            public string Instructor { get; set; }
            public string LessonType { get; set; }
            public DateTime Date { get; set; }
            public string DateLabel { get { return Date.ToString("dd MMM yyyy"); } }
            public string TimeLabel { get; set; }
            public string Vehicle { get; set; }
            public string Status { get; set; }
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
