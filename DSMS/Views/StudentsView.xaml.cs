using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;

namespace DSMS.Views
{
    public partial class StudentsView : UserControl
    {
        private readonly List<StudentPreview> sampleStudents = new List<StudentPreview>();
        private bool initialized;

        public StudentsView()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (initialized) return;
            if (Session.CurrentUser == null ||
                (Session.CurrentUser.GetRole() != "Admin" && Session.CurrentUser.GetRole() != "Receptionist"))
            {
                IsEnabled = false;
                return;
            }
            // Fictional display-only records, not valid registration data.
            sampleStudents.Add(new StudentPreview { StudentId = 1, FullName = "Kamal Perera", NIC = "DEMO-NIC-01", Phone = "07X0000001", Gender = "Male", DateOfBirth = new DateTime(2000, 1, 10), RegistrationDate = DateTime.Today, Address = "Demo address 1", Status = "Active" });
            sampleStudents.Add(new StudentPreview { StudentId = 2, FullName = "Nimal Silva", NIC = "DEMO-NIC-02", Phone = "07X0000002", Gender = "Male", DateOfBirth = new DateTime(2001, 2, 12), RegistrationDate = DateTime.Today, Address = "Demo address 2", Status = "Active" });
            sampleStudents.Add(new StudentPreview { StudentId = 3, FullName = "Amaya Fernando", NIC = "DEMO-NIC-03", Phone = "07X0000003", Gender = "Female", DateOfBirth = new DateTime(2002, 3, 15), RegistrationDate = DateTime.Today, Address = "Demo address 3", Status = "Active" });
            sampleStudents.Add(new StudentPreview { StudentId = 4, FullName = "Sahan Perera", NIC = "DEMO-NIC-04", Phone = "07X0000004", Gender = "Male", DateOfBirth = new DateTime(2000, 4, 20), RegistrationDate = DateTime.Today, Address = "Demo address 4", Status = "Inactive" });
            initialized = true;
            txtTotal.Text = sampleStudents.Count.ToString("D2");
            txtActive.Text = sampleStudents.Count(s => s.Status == "Active").ToString("D2");
            txtInactive.Text = sampleStudents.Count(s => s.Status == "Inactive").ToString("D2");
            ApplyFilters();
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized) ApplyFilters();
        }

        private void ApplyFilters()
        {
            string search = txtSearchStudents.Text.Trim();
            ComboBoxItem item = cmbStatusFilter.SelectedItem as ComboBoxItem;
            string status = item == null ? "All statuses" : Convert.ToString(item.Content);
            var filtered = sampleStudents.Where(s =>
                (s.FullName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 s.NIC.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 s.Phone.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (status == "All statuses" || s.Status == status)).ToList();
            Editor.Visibility = Visibility.Collapsed;
            dgStudents.ItemsSource = filtered;
            txtResults.Text = filtered.Count + " student(s)";
        }

        private void Students_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized) return;
            StudentPreview selected = dgStudents.SelectedItem as StudentPreview;
            Editor.Visibility = Visibility.Collapsed;
            btnEdit.IsEnabled = selected != null;
            btnHistory.IsEnabled = selected != null;
            btnStatus.IsEnabled = selected != null;
            btnStatus.Content = selected != null && selected.Status == "Inactive" ? "Activate" : "Deactivate";
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            dgStudents.SelectedItem = null;
            txtFullName.Clear(); txtNIC.Clear(); txtPhone.Clear();
            txtEmail.Clear(); txtAddress.Clear();
            dpDateOfBirth.SelectedDate = null;
            dpRegistrationDate.SelectedDate = DateTime.Today;
            cmbGender.SelectedIndex = -1;
            cmbStatus.SelectedIndex = 0;
            OpenEditor("Register new student", "Register Student");
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            StudentPreview selected = dgStudents.SelectedItem as StudentPreview;
            if (selected == null) return;
            txtFullName.Text = selected.FullName;
            txtNIC.Text = selected.NIC;
            txtPhone.Text = selected.Phone;
            txtEmail.Text = selected.Email ?? "";
            txtAddress.Text = selected.Address;
            dpDateOfBirth.SelectedDate = selected.DateOfBirth;
            dpRegistrationDate.SelectedDate = selected.RegistrationDate;
            cmbGender.SelectedIndex = selected.Gender == "Male" ? 0 : selected.Gender == "Female" ? 1 : 2;
            cmbStatus.SelectedIndex = selected.Status == "Active" ? 0 : 1;
            OpenEditor("Edit student", "Save Changes");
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

        private void History_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Student history will be connected after the related modules are ready.", "UI Preview", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Status changes will be implemented in the functionality phase. No student was changed.", "UI Preview", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public class StudentPreview
        {
            public int StudentId { get; set; }
            public string FullName { get; set; }
            public string NIC { get; set; }
            public DateTime DateOfBirth { get; set; }
            public string Gender { get; set; }
            public string Phone { get; set; }
            public string Email { get; set; }
            public string Address { get; set; }
            public DateTime RegistrationDate { get; set; }
            public string Status { get; set; }
        }
    }
}
