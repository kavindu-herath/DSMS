using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using Google.Protobuf.Reflection;
using Org.BouncyCastle.Asn1.Cmp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class InstructorsView : UserControl
    {
        private List<Instructor> instructors = new List<Instructor>();
        private readonly InstructorService instructorService = new InstructorService();
        private bool initialized;
        private bool registering;
        private int editingInstructorId;
        private string editingStatus;

        public InstructorsView()
        {
            InitializeComponent();
        }

        private bool CanEdit()
        {
            return Session.CurrentUser != null && Session.CurrentUser.GetRole() == "Admin";
        }

        private static void LogTechnicalError(string operation, Exception ex)
        {
            try
            {
                Trace.TraceError("InstructorsView {0} failed: {1}", operation, ex);
            }
            catch
            {
                // Logging must not interrupt error handling.
            }
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (Session.CurrentUser == null ||
                (Session.CurrentUser.GetRole() != "Admin" && Session.CurrentUser.GetRole() != "Receptionist"))
            {
                IsEnabled = false;
                return;
            }
            if (initialized) return;
            btnAdd.IsEnabled = CanEdit();
            initialized = true;
            LoadInstructors();
        }


        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            string role = Session.CurrentUser?.GetRole();

            if (role != "Admin" && role != "Receptionist")
            {
                return;
            }

            btnRefresh.IsEnabled = false;
            txtDataNotice.Text = "Refreshing instructor records...";

            try
            {
                LoadInstructors();
            }
            finally
            {
                btnRefresh.IsEnabled = true;
            }
        }


        private void LoadInstructors()
        {
            try
            {
                instructors = instructorService.GetAllInstructors();
                txtTotal.Text = instructors.Count.ToString("D2");
                txtActive.Text = instructors.Count(x => x.Status == "Active").ToString("D2");
                txtInactive.Text = instructors.Count(x => x.Status == "Inactive").ToString("D2");
                txtDataNotice.Text = "Database records • Instructor management enabled.";
                btnAdd.IsEnabled = CanEdit();
                ApplyFilters();
            }

            catch (Exception ex)
            {
                LogTechnicalError("Load instructors", ex);
                instructors.Clear();
                ApplyFilters();

                txtTotal.Text = "—";
                txtActive.Text = "—";
                txtInactive.Text = "—";

                txtResults.Text = "Records unavailable";
                txtDataNotice.Text = "Unable to load instructor records. Please refresh and try again.";

                btnAdd.IsEnabled = false;
                initialized = false;

                MessageBox.Show(
                    "Unable to load instructor records. Please refresh and try again.",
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
            string search = txtSearchInstructors.Text.Trim();
            ComboBoxItem item = cmbStatusFilter.SelectedItem as ComboBoxItem;
            string status = item == null ? "All statuses" : Convert.ToString(item.Content);
            var filtered = instructors.Where(x =>
                ((x.FullName ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (x.NIC ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (x.Phone ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (x.LicenseNumber ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (status == "All statuses" || x.Status == status)).ToList();
            Editor.Visibility = Visibility.Collapsed;
            dgInstructors.SelectedItem = null;
            dgInstructors.ItemsSource = filtered;
            btnEdit.IsEnabled = false;
            btnStatus.IsEnabled = false;
            btnProfile.IsEnabled = false;
            btnStatus.Content = "Deactivate";
            txtResults.Text = filtered.Count + " instructor(s)";
        }

        private void Instructors_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized) return;
            Instructor selected = dgInstructors.SelectedItem as Instructor;
            Editor.Visibility = Visibility.Collapsed;
            btnEdit.IsEnabled = selected != null && CanEdit();
            btnStatus.IsEnabled = selected != null && CanEdit();
            btnProfile.IsEnabled = selected != null;
            btnStatus.Content = selected != null && selected.Status == "Inactive" ? "Activate" : "Deactivate";
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            dgInstructors.SelectedItem = null;
            txtFullName.Clear(); txtNIC.Clear(); txtPhone.Clear(); txtAddress.Clear();
            txtLicenseNumber.Clear(); txtVehicleCategory.Clear(); txtQualifications.Clear();
            txtStartTime.Text = "08:00"; txtEndTime.Text = "17:00";
            SetWorkingDays("Mon,Tue,Wed,Thu,Fri");
            cmbStatus.SelectedIndex = 0;
            registering = true;
            editingInstructorId = 0;
            cmbStatus.IsEnabled = true;
            OpenEditor("Register new instructor", "Register Instructor");
        }

        private void SetWorkingDays(string days)
        {
            string raw = (days ?? string.Empty).Trim();
            string[] week = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            string[] full = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
            var selected = new List<string>();
            foreach (string part in raw.Replace('–', '-').Replace('—', '-').Split(','))
            {
                string[] range = part.Trim().Split('-');
                int first = Array.FindIndex(week, d => string.Equals(d, range[0].Trim(), StringComparison.OrdinalIgnoreCase));
                if (first < 0) first = Array.FindIndex(full, d => string.Equals(d, range[0].Trim(), StringComparison.OrdinalIgnoreCase));
                if (first < 0) continue;
                if (range.Length == 1) { selected.Add(week[first]); continue; }
                if (range.Length != 2) continue;
                int last = Array.FindIndex(week, d => string.Equals(d, range[1].Trim(), StringComparison.OrdinalIgnoreCase));
                if (last < 0) last = Array.FindIndex(full, d => string.Equals(d, range[1].Trim(), StringComparison.OrdinalIgnoreCase));
                if (last >= first)
                    for (int i = first; i <= last; i++) selected.Add(week[i]);
            }
            foreach (CheckBox box in WorkingDaysPanel.Children.OfType<CheckBox>())
                box.IsChecked = selected.Contains(Convert.ToString(box.Content));
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            Instructor selected = dgInstructors.SelectedItem as Instructor;
            if (selected == null) return;
            txtFullName.Text = selected.FullName; txtNIC.Text = selected.NIC;
            txtPhone.Text = selected.Phone; txtAddress.Text = selected.Address;
            txtLicenseNumber.Text = selected.LicenseNumber;
            txtVehicleCategory.Text = selected.VehicleCategory;
            txtQualifications.Text = selected.Qualifications;
            SetWorkingDays(selected.WorkingDays);
            txtStartTime.Text = FormatTime(selected.StartTime); txtEndTime.Text = FormatTime(selected.EndTime);
            cmbStatus.SelectedIndex = selected.Status == "Active" ? 0 : 1;
            registering = false;
            editingInstructorId = selected.InstructorId;
            editingStatus = selected.Status;
            cmbStatus.IsEnabled = false;
            OpenEditor("Edit instructor", "Save Changes");
        }

        private void OpenEditor(string title, string buttonText)
        {
            txtEditorTitle.Text = title;
            btnSave.Content = buttonText;
            btnSave.IsEnabled = CanEdit();
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
            txtFullName.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit() || Editor.Visibility != Visibility.Visible) return;
            if (!registering && editingInstructorId <= 0) return;
            bool isNew = registering;
            string action = isNew ? "Registration" : "Update";

            TimeSpan start, end;
            if (!TimeSpan.TryParseExact(txtStartTime.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out start) ||
                !TimeSpan.TryParseExact(txtEndTime.Text.Trim(), @"hh\:mm", CultureInfo.InvariantCulture, out end))
            {
                MessageBox.Show("Enter working hours in HH:mm format (e.g. 08:00).", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ComboBoxItem status = cmbStatus.SelectedItem as ComboBoxItem;
            Instructor instructor = new Instructor
            {
                InstructorId = isNew ? 0 : editingInstructorId,
                FullName = txtFullName.Text.Trim(),
                NIC = txtNIC.Text.Trim(),
                Phone = txtPhone.Text.Trim(),
                Address = txtAddress.Text.Trim(),
                LicenseNumber = txtLicenseNumber.Text.Trim(),
                VehicleCategory = txtVehicleCategory.Text.Trim(),
                Qualifications = txtQualifications.Text.Trim(),
                WorkingDays = string.Join(",", WorkingDaysPanel.Children.OfType<CheckBox>()
                    .Where(box => box.IsChecked == true).Select(box => Convert.ToString(box.Content))),
                StartTime = start,
                EndTime = end,
                Status = isNew ? (status == null ? string.Empty : Convert.ToString(status.Content)) : editingStatus
            };

            btnSave.IsEnabled = false;
            try
            {
                if (isNew)
                    instructorService.RegisterInstructor(instructor);
                else
                    instructorService.UpdateInstructor(instructor);
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                LogTechnicalError("Save instructor", ex);
                MessageBox.Show("Unable to save instructor changes. Please check the connection and try again.", "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = CanEdit();
                return;
            }
            catch (Exception ex)
            {
                LogTechnicalError("Save instructor", ex);
                MessageBox.Show("Unable to save instructor changes. Please review the details and try again.",
                    action, MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = CanEdit();
                return;
            }

            registering = false;
            Editor.Visibility = Visibility.Collapsed;
            txtSearchInstructors.Clear();
            cmbStatusFilter.SelectedIndex = 0;
            LoadInstructors();
            MessageBox.Show(isNew ? "Instructor registered successfully." : "Instructor updated successfully.", action, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Editor.Visibility = Visibility.Collapsed;
        }

        private void Profile_Click(object sender, RoutedEventArgs e)
        {
            Instructor x = dgInstructors.SelectedItem as Instructor;
            if (x == null) return;
            MessageBox.Show(x.FullName + "\nNIC: " + x.NIC + "\nPhone: " + x.Phone + "\nAddress: " + x.Address + "\nLicense: " + x.LicenseNumber + "\nCategory: " + x.VehicleCategory + "\nQualifications: " + x.Qualifications + "\nWorking days: " + x.WorkingDays + "\nHours: " + FormatTime(x.StartTime) + " - " + FormatTime(x.EndTime) + "\nStatus: " + x.Status, "Instructor profile", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            Instructor selected = dgInstructors.SelectedItem as Instructor;
            if (selected == null) return;
            string oldStatus = selected.Status;
            string newStatus = oldStatus == "Active" ? "Inactive" : "Active";
            string action = newStatus == "Inactive" ? "deactivate" : "activate";
            string warning = newStatus == "Inactive"
                ? "\nLinked instructor accounts cannot log in while this profile is inactive. Existing records are preserved."
                : "\nExisting user account status is not changed.";
            if (MessageBox.Show("Are you sure you want to " + action + " this instructor?" + warning,
                "Confirm Status Change", MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;

            btnStatus.IsEnabled = false;
            try
            {
                instructorService.ChangeInstructorStatus(selected.InstructorId, oldStatus, newStatus);
            }
            catch (MySql.Data.MySqlClient.MySqlException ex)
            {
                LogTechnicalError("Update instructor status", ex);
                MessageBox.Show("Unable to update instructor status. Please check the connection and try again.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                LoadInstructors();
                return;
            }
            catch (Exception ex)
            {
                LogTechnicalError("Update instructor status", ex);
                MessageBox.Show("Unable to update instructor status. Please refresh and try again.",
                    "Status Change", MessageBoxButton.OK, MessageBoxImage.Warning);
                LoadInstructors();
                return;
            }
            Editor.Visibility = Visibility.Collapsed;
            LoadInstructors();
            MessageBox.Show("Instructor status updated successfully.", "Status Change",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static string FormatTime(TimeSpan time)
        {
            return time.ToString(@"hh\:mm");
        }
    }
}

