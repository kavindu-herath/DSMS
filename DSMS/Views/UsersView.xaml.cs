using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class UsersView : UserControl
    {
        private readonly List<UserPreview> sampleUsers = new List<UserPreview>();
        private bool initialized;

        public UsersView()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (initialized) return;
            // Fictional UI samples only. Replace with UserService data later.
            sampleUsers.Add(new UserPreview { UserId = 1, FullName = "Demo Administrator", Username = "demo_admin", Role = "Admin", Status = "Active", InstructorName = "—", CreatedAt = new DateTime(2026, 12, 1) });
            sampleUsers.Add(new UserPreview { UserId = 2, FullName = "Demo Receptionist", Username = "demo_reception", Role = "Receptionist", Status = "Active", InstructorName = "—", CreatedAt = new DateTime(2026, 12, 2) });
            sampleUsers.Add(new UserPreview { UserId = 3, FullName = "Demo Instructor", Username = "demo_instructor", Role = "Instructor", Status = "Active", InstructorName = "Demo Instructor", CreatedAt = new DateTime(2026, 12, 3) });
            sampleUsers.Add(new UserPreview { UserId = 4, FullName = "Demo Staff", Username = "demo_staff", Role = "Receptionist", Status = "Inactive", InstructorName = "—", CreatedAt = new DateTime(2026, 12, 4) });
            initialized = true;
            txtTotal.Text = sampleUsers.Count.ToString();
            txtActive.Text = sampleUsers.Count(u => u.Status == "Active").ToString();
            txtInactive.Text = sampleUsers.Count(u => u.Status == "Inactive").ToString();
            ApplyFilters();
        }

        private static string SelectedText(ComboBox box)
        {
            ComboBoxItem item = box.SelectedItem as ComboBoxItem;
            return item == null ? "" : Convert.ToString(item.Content);
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized) ApplyFilters();
        }

        private void ApplyFilters()
        {
            string search = txtSearchUsers.Text.Trim();
            string role = SelectedText(cmbRoleFilter);
            string status = SelectedText(cmbStatusFilter);
            List<UserPreview> filtered = sampleUsers.Where(u =>
                (u.FullName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 u.Username.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (role == "All roles" || u.Role == role) &&
                (status == "All statuses" || u.Status == status)).ToList();
            dgUsers.ItemsSource = filtered;
            txtResults.Text = filtered.Count + " account(s)";
        }

        private void Users_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized) return;
            UserPreview selected = dgUsers.SelectedItem as UserPreview;
            btnEdit.IsEnabled = selected != null;
            btnReset.IsEnabled = selected != null;
            btnStatus.IsEnabled = selected != null;
            btnStatus.Content = selected != null && selected.Status == "Inactive" ? "Activate" : "Deactivate";
        }

        private void OpenEditor(string title, string hint, bool profile, bool password)
        {
            txtEditorTitle.Text = title;
            txtEditorHint.Text = hint;
            ProfileFields.Visibility = profile ? Visibility.Visible : Visibility.Collapsed;
            PasswordFields.Visibility = password ? Visibility.Visible : Visibility.Collapsed;
            txtPassword.Clear();
            txtConfirmPassword.Clear();
            Editor.Visibility = Visibility.Visible;
            UpdateInstructorFields();
            Editor.BringIntoView();
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            txtFullName.Clear(); txtUsername.Clear();
            cmbRole.SelectedIndex = 1; cmbStatus.SelectedIndex = 0;
            cmbInstructor.SelectedIndex = -1;
            btnSave.Content = "Save User";
            OpenEditor("Add new user", "Create a staff login account.", true, true);
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            UserPreview selected = dgUsers.SelectedItem as UserPreview;
            if (selected == null) return;
            txtFullName.Text = selected.FullName; txtUsername.Text = selected.Username;
            cmbRole.SelectedIndex = selected.Role == "Admin" ? 0 : selected.Role == "Receptionist" ? 1 : 2;
            cmbStatus.SelectedIndex = selected.Status == "Active" ? 0 : 1;
            cmbInstructor.SelectedIndex = selected.Role == "Instructor" ? 0 : -1;
            btnSave.Content = "Save Changes";
            OpenEditor("Edit user", "Update account details without changing the password.", true, false);
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            UserPreview selected = dgUsers.SelectedItem as UserPreview;
            if (selected == null) return;
            btnSave.Content = "Reset Password";
            OpenEditor("Reset password", "Set a new password for " + selected.Username + ".", false, true);
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            UserPreview selected = dgUsers.SelectedItem as UserPreview;
            if (selected == null) return;
            MessageBox.Show("Status changes will be implemented in the functionality phase. No account was changed.", "UI Preview", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Role_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (initialized) UpdateInstructorFields();
        }

        private void UpdateInstructorFields()
        {
            bool show = ProfileFields.Visibility == Visibility.Visible && SelectedText(cmbRole) == "Instructor";
            InstructorFields.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) cmbInstructor.SelectedIndex = -1;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            txtPassword.Clear(); txtConfirmPassword.Clear();
            Editor.Visibility = Visibility.Collapsed;
        }

        public class UserPreview
        {
            public int UserId { get; set; }
            public string FullName { get; set; }
            public string Username { get; set; }
            public string Role { get; set; }
            public string Status { get; set; }
            public string InstructorName { get; set; }
            public DateTime CreatedAt { get; set; }
        }
    }
}
