using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class StudentsView : UserControl
    {
        private readonly StudentService studentService = new StudentService();
        private List<Student> students = new List<Student>();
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
            LoadStudents();
        }

        private void LoadStudents()
        {
            try
            {
                students = studentService.GetAllStudents();
                initialized = true;
                txtTotal.Text = students.Count.ToString("D2");
                txtActive.Text = students.Count(s => s.Status == "Active").ToString("D2");
                txtInactive.Text = students.Count(s => s.Status == "Inactive").ToString("D2");
                ApplyFilters();
            }
            catch (Exception ex)
            {
                initialized = false;
                students.Clear();
                dgStudents.ItemsSource = null;
                txtTotal.Text = txtActive.Text = txtInactive.Text = "—";
                txtResults.Text = "Unable to load students";
                Editor.Visibility = Visibility.Collapsed;
                IsEnabled = false;
                System.Diagnostics.Debug.WriteLine(ex.GetType().Name + ": " + ex.Message);
                MessageBox.Show("Unable to load students. Check the database connection and students table, then reopen this module.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            var filtered = students.Where(s =>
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
            Student selected = dgStudents.SelectedItem as Student;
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
            Student selected = dgStudents.SelectedItem as Student;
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

    }
}
