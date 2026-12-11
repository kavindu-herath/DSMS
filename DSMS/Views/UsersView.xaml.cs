using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Models;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class UsersView : UserControl
    {
        private readonly UserService userService = new UserService();
        private List<UserAccount> users = new List<UserAccount>();
        private bool initialized;
        private bool creatingUser;
        private int? editingUserId;
        private int? resettingUserId;

        public UsersView()
        {
            InitializeComponent();
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (initialized) return;
            LoadUsers();
        }

        private void LoadUsers()
        {
            try
            {
                users = userService.GetAllUsers();
                initialized = true;
                txtTotal.Text = users.Count.ToString();
                txtActive.Text = users.Count(u => u.Status == "Active").ToString();
                txtInactive.Text = users.Count(u => u.Status == "Inactive").ToString();
                ApplyFilters();
            }
            catch (Exception)
            {
                initialized = false;
                MessageBox.Show("Unable to load users from the database.",
                    "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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
            List<UserAccount> filtered = users.Where(u =>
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
            UserAccount selected = dgUsers.SelectedItem as UserAccount;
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
            if (!initialized) return;
            try
            {
                cmbInstructor.ItemsSource = userService.GetAvailableInstructors();
            }
            catch (Exception)
            {
                MessageBox.Show("Unable to load available instructors.", "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            resettingUserId = null;
            creatingUser = true;
            editingUserId = null;
            btnSave.IsEnabled = true;
            txtFullName.Clear(); txtUsername.Clear();
            cmbRole.SelectedIndex = 1; cmbStatus.SelectedIndex = 0;
            cmbInstructor.SelectedIndex = -1;
            btnSave.Content = "Save User";
            OpenEditor("Add new user", "Create a staff login account.", true, true);
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            UserAccount selected = dgUsers.SelectedItem as UserAccount;
            if (selected == null || !initialized) return;
            try
            {
                cmbInstructor.ItemsSource = userService.GetInstructorsForEdit(selected.UserId);
            }
            catch (Exception)
            {
                MessageBox.Show("Unable to load instructors.", "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            resettingUserId = null;
            creatingUser = false;
            editingUserId = selected.UserId;
            txtFullName.Text = selected.FullName;
            txtUsername.Text = selected.Username;
            cmbRole.SelectedIndex = selected.Role == "Admin" ? 0 : selected.Role == "Receptionist" ? 1 : 2;
            cmbStatus.SelectedIndex = selected.Status == "Active" ? 0 : 1;
            btnSave.IsEnabled = true;
            btnSave.Content = "Save Changes";
            OpenEditor("Edit user", "Update account details without changing the password.", true, false);
            cmbInstructor.SelectedValue = selected.InstructorId;
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            UserAccount selected = dgUsers.SelectedItem as UserAccount;
            if (selected == null || !initialized) return;
            creatingUser = false;
            editingUserId = null;
            resettingUserId = selected.UserId;
            btnSave.IsEnabled = true;
            btnSave.Content = "Reset Password";
            OpenEditor("Reset password", "Set a new password for " + selected.Username + ".", false, true);
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            UserAccount selected = dgUsers.SelectedItem as UserAccount;
            if (selected == null || !initialized) return;
            string newStatus = selected.Status == "Active" ? "Inactive" : "Active";
            string action = newStatus == "Active" ? "Activate" : "Deactivate";
            if (MessageBox.Show(action + " account " + selected.Username + "?",
                "Confirm account status", MessageBoxButton.YesNo,
                MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            try
            {
                userService.ChangeUserStatus(selected.UserId, newStatus);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "Permission Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            catch (Exception)
            {
                MessageBox.Show("Unable to change account status. Check the database connection and try again.",
                    "Account Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            Cancel_Click(sender, e);
            LoadUsers();
            MessageBox.Show("Account status updated successfully.", "Success");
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

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!initialized) return;
            if (resettingUserId.HasValue)
            {
                ResetSelectedPassword(sender, e);
                return;
            }
            if (!creatingUser && !editingUserId.HasValue) return;
            bool isNew = creatingUser;
            if (isNew && txtPassword.Password != txtConfirmPassword.Password)
            {
                MessageBox.Show("Passwords do not match.", "Validation");
                return;
            }
            string role = SelectedText(cmbRole);
            int? instructorId = null;
            if (role == "Instructor" && cmbInstructor.SelectedValue is int)
                instructorId = (int)cmbInstructor.SelectedValue;

            try
            {
                btnSave.IsEnabled = false;
                if (isNew)
                    userService.CreateUser(txtFullName.Text, txtUsername.Text,
                        role, instructorId, SelectedText(cmbStatus), txtPassword.Password);
                else
                    userService.UpdateUser(editingUserId.Value, txtFullName.Text,
                        txtUsername.Text, role, instructorId, SelectedText(cmbStatus));
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = true;
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "Permission Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = true;
                return;
            }
            catch (Exception)
            {
                MessageBox.Show("Unable to save the account. Check the database connection.",
                    "Account Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = true;
                return;
            }
            Cancel_Click(sender, e);
            txtSearchUsers.Clear();
            cmbRoleFilter.SelectedIndex = 0;
            cmbStatusFilter.SelectedIndex = 0;
            LoadUsers();
            MessageBox.Show(isNew ? "User account created successfully." : "User account updated successfully.", "Success");
        }

        private void ResetSelectedPassword(object sender, RoutedEventArgs e)
        {
            if (txtPassword.Password != txtConfirmPassword.Password)
            {
                MessageBox.Show("Passwords do not match.", "Validation");
                return;
            }
            if (MessageBox.Show("Reset this account's password?", "Confirm password reset",
                MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;
            try
            {
                btnSave.IsEnabled = false;
                userService.ResetPassword(resettingUserId.Value, txtPassword.Password);
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = true;
                return;
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "Permission Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                btnSave.IsEnabled = true;
                return;
            }
            catch (Exception)
            {
                MessageBox.Show("Unable to reset the password. Check the database connection.",
                    "Account Error", MessageBoxButton.OK, MessageBoxImage.Error);
                btnSave.IsEnabled = true;
                return;
            }
            Cancel_Click(sender, e);
            MessageBox.Show("Password reset successfully.", "Success");
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            creatingUser = false;
            editingUserId = null;
            resettingUserId = null;
            btnSave.IsEnabled = false;
            txtPassword.Clear(); txtConfirmPassword.Clear();
            Editor.Visibility = Visibility.Collapsed;
        }

    }
}
