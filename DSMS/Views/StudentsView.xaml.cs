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
        private bool registering;
        private int editingStudentId;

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
            dgStudents.SelectedItem = null;
            btnEdit.IsEnabled = btnHistory.IsEnabled = btnStatus.IsEnabled = false;
            btnStatus.Content = "Deactivate";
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
            editingStudentId = 0;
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
            editingStudentId = selected.StudentId;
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
            registering = buttonText == "Register Student";
            btnSave.IsEnabled = true;
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
            txtFullName.Focus();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized || Editor.Visibility != Visibility.Visible) return;
            if (!registering && editingStudentId <= 0) return;
            bool isNew = registering;
            if (!dpDateOfBirth.SelectedDate.HasValue || !dpRegistrationDate.SelectedDate.HasValue)
            {
                MessageBox.Show("Select both dates.", "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var gender = cmbGender.SelectedItem as ComboBoxItem;
            var status = cmbStatus.SelectedItem as ComboBoxItem;
            Student student = new Student
            {
                StudentId = isNew ? 0 : editingStudentId,
                FullName = txtFullName.Text,
                NIC = txtNIC.Text,
                DateOfBirth = dpDateOfBirth.SelectedDate.Value,
                Gender = gender == null ? "" : Convert.ToString(gender.Content),
                Phone = txtPhone.Text,
                Email = txtEmail.Text,
                Address = txtAddress.Text,
                RegistrationDate = dpRegistrationDate.SelectedDate.Value,
                Status = status == null ? "" : Convert.ToString(status.Content)
            };
            btnSave.IsEnabled = false;
            try
            {
                if (isNew) studentService.RegisterStudent(student);
                else studentService.UpdateStudent(student);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = true;
                return;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
                MessageBox.Show("Unable to confirm save. Reopen the module and check whether the changes were saved before retrying.", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Editor.Visibility = Visibility.Collapsed;
                LoadStudents();
                return;
            }
            registering = false;
            editingStudentId = 0;
            Editor.Visibility = Visibility.Collapsed;
            MessageBox.Show(isNew ? "Student registered successfully." : "Student updated successfully.", isNew ? "Registration" : "Update", MessageBoxButton.OK, MessageBoxImage.Information);
            txtSearchStudents.Clear();
            cmbStatusFilter.SelectedIndex = 0;
            LoadStudents();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Editor.Visibility = Visibility.Collapsed;
        }

        private void History_Click(object sender,RoutedEventArgs e)
        {
            if (Session.CurrentUser == null ||
                (Session.CurrentUser.GetRole() != "Admin" &&
                 Session.CurrentUser.GetRole() != "Receptionist"))
            {
                MessageBox.Show(
                    "Access denied.",
                    "Student History",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            Student selected =
                dgStudents.SelectedItem as Student;

            if (selected == null)
            {
                MessageBox.Show(
                    "Please select a student first.",
                    "Student History",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            StudentHistoryWindow historyWindow =
                new StudentHistoryWindow(
                    selected.StudentId);

            Window owner = Window.GetWindow(this);

            if (owner != null)
            {
                historyWindow.Owner = owner;
            }

            historyWindow.ShowDialog();
        }


        private void Status_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized) return;
            Student selected = dgStudents.SelectedItem as Student;
            if (selected == null) return;
            string newStatus = selected.Status == "Active" ? "Inactive" : "Active";
            string action = newStatus == "Active" ? "Activate" : "Deactivate";
            if (MessageBox.Show(action + " " + selected.FullName + "?",
                "Confirm Status Change", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            btnStatus.IsEnabled = false;
            try
            {
                studentService.ChangeStudentStatus(selected.StudentId, selected.Status, newStatus);
                MessageBox.Show("Student status updated successfully.", "Status Update",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Status Update", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
                MessageBox.Show("Unable to confirm status change. Check the refreshed record before retrying.",
                    "Status Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            LoadStudents();
        }

    }
}
