using DSMS.Helpers;
using Google.Protobuf.Reflection;
using Org.BouncyCastle.Asn1.Cmp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class InstructorsView : UserControl
    {
        private readonly List<InstructorPreview> sampleInstructors = new List<InstructorPreview>();
        private bool initialized;

        public InstructorsView()
        {
            InitializeComponent();
        }

        private bool CanEdit()
        {
            return Session.CurrentUser != null && Session.CurrentUser.GetRole() == "Admin";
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
            sampleInstructors.Add(new InstructorPreview { InstructorId = 1, FullName = "Kamal Perera", NIC = "DEMO-NIC-01", Phone = "07X0000001", Address = "Demo address 1", LicenseNumber = "DEMO-LIC-001", VehicleCategory = "B", Qualifications = "Demo qualification", WorkingDays = "Mon,Tue,Wed,Thu,Fri", StartTime = "08:00", EndTime = "17:00", Status = "Active" });
            sampleInstructors.Add(new InstructorPreview { InstructorId = 2, FullName = "Nimal Silva", NIC = "DEMO-NIC-02", Phone = "07X0000002", Address = "Demo address 2", LicenseNumber = "DEMO-LIC-002", VehicleCategory = "A, B", Qualifications = "Demo qualification", WorkingDays = "Mon,Tue,Wed,Thu,Fri,Sat", StartTime = "08:00", EndTime = "17:00", Status = "Active" });
            sampleInstructors.Add(new InstructorPreview { InstructorId = 3, FullName = "Saman Fernando", NIC = "DEMO-NIC-03", Phone = "07X0000003", Address = "Demo address 3", LicenseNumber = "DEMO-LIC-003", VehicleCategory = "B", Qualifications = "Demo qualification", WorkingDays = "Mon,Tue,Wed,Thu,Fri", StartTime = "08:00", EndTime = "17:00", Status = "Inactive" });
            initialized = true;
            txtTotal.Text = sampleInstructors.Count.ToString("D2");
            txtActive.Text = sampleInstructors.Count(x => x.Status == "Active").ToString("D2");
            txtInactive.Text = sampleInstructors.Count(x => x.Status == "Inactive").ToString("D2");
            ApplyFilters();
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
            var filtered = sampleInstructors.Where(x =>
                (x.FullName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 x.NIC.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 x.Phone.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 x.LicenseNumber.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (status == "All statuses" || x.Status == status)).ToList();
            Editor.Visibility = Visibility.Collapsed;
            dgInstructors.SelectedItem = null;
            dgInstructors.ItemsSource = filtered;
            txtResults.Text = filtered.Count + " instructor(s)";
        }

        private void Instructors_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized) return;
            InstructorPreview selected = dgInstructors.SelectedItem as InstructorPreview;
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
            OpenEditor("Register new instructor", "Register Instructor");
        }

        private void SetWorkingDays(string days)
        {
            string[] selected = days.Split(',');
            foreach (CheckBox box in WorkingDaysPanel.Children.OfType<CheckBox>())
                box.IsChecked = selected.Contains(Convert.ToString(box.Content));
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            InstructorPreview selected = dgInstructors.SelectedItem as InstructorPreview;
            if (selected == null) return;
            txtFullName.Text = selected.FullName; txtNIC.Text = selected.NIC;
            txtPhone.Text = selected.Phone; txtAddress.Text = selected.Address;
            txtLicenseNumber.Text = selected.LicenseNumber;
            txtVehicleCategory.Text = selected.VehicleCategory;
            txtQualifications.Text = selected.Qualifications;
            SetWorkingDays(selected.WorkingDays);
            txtStartTime.Text = selected.StartTime; txtEndTime.Text = selected.EndTime;
            cmbStatus.SelectedIndex = selected.Status == "Active" ? 0 : 1;
            OpenEditor("Edit instructor", "Save Changes");
        }

        private void OpenEditor(string title, string buttonText)
        {
            txtEditorTitle.Text = title;
            btnSave.Content = buttonText;
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
            txtFullName.Focus();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Editor.Visibility = Visibility.Collapsed;
        }

        private void Profile_Click(object sender, RoutedEventArgs e)
        {
            InstructorPreview x = dgInstructors.SelectedItem as InstructorPreview;
            if (x == null) return;
            MessageBox.Show(x.FullName + "\nNIC: " + x.NIC + "\nPhone: " + x.Phone + "\nAddress: " + x.Address + "\nLicense: " + x.LicenseNumber + "\nCategory: " + x.VehicleCategory + "\nQualifications: " + x.Qualifications + "\nWorking days: " + x.WorkingDays + "\nHours: " + x.StartTime + " - " + x.EndTime + "\nStatus: " + x.Status, "Sample instructor profile", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            MessageBox.Show("Status changes will be implemented in the functionality phase. No record was changed.", "UI Preview", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public class InstructorPreview
        {
            public int InstructorId { get; set; }
            public string FullName { get; set; }
            public string NIC { get; set; }
            public string Phone { get; set; }
            public string Address { get; set; }
            public string LicenseNumber { get; set; }
            public string VehicleCategory { get; set; }
            public string Qualifications { get; set; }
            public string WorkingDays { get; set; }
            public string StartTime { get; set; }
            public string EndTime { get; set; }
            public string Status { get; set; }
        }
    }
}
