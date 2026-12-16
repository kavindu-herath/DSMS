using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;

namespace DSMS.Views
{
    public partial class PackagesView : UserControl
    {
        private readonly List<Package> packages = new List<Package>();
        private readonly PackageService service = new PackageService();
        private Package editingPackage;
        private bool ready;
        private bool dataAvailable;

        public PackagesView()
        {
            InitializeComponent();
            if (Session.CurrentUser == null ||
                (Session.CurrentUser.GetRole() != "Admin" &&
                 Session.CurrentUser.GetRole() != "Receptionist"))
            {
                IsEnabled = false;
                txtDataNotice.Text = "Access denied.";
                return;
            }
            bool admin = CanManagePackages();
            btnNewPackage.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
            btnEdit.Visibility = btnNewPackage.Visibility;
            btnStatus.Visibility = btnNewPackage.Visibility;
            ready = true;
            LoadPackages();
        }

        private bool CanManagePackages()
        {
            return Session.CurrentUser != null &&
                   Session.CurrentUser.GetRole() == "Admin";
        }

        private void LoadPackages()
        {
            packages.Clear();
            dataAvailable = false;
            try
            {
                packages.AddRange(service.GetAllPackages());
                dataAvailable = true;
                txtDataNotice.Text = "Database records • Changes are saved to MySQL.";
            }
            catch (MySqlException)
            {
                txtDataNotice.Text = "Unable to load database records. Check the database connection and packages table, then reopen this page.";
            }
            catch (UnauthorizedAccessException)
            {
                txtDataNotice.Text = "Access denied. Please log in with an authorized account.";
            }
            RefreshPackages();
        }

        private void RefreshPackages()
        {
            if (!ready) return;
            string keyword = txtSearch.Text.Trim();
            string status = (cmbStatusFilter.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "All statuses";
            var filtered = packages.Where(p =>
                ((p.PackageName ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                 (p.VehicleCategory ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0) &&
                (status == "All statuses" || p.Status == status)).ToList();
            dgPackages.ItemsSource = filtered;
            dgPackages.SelectedItem = null;
            txtTotal.Text = dataAvailable ? packages.Count.ToString() : "—";
            txtActive.Text = dataAvailable ? packages.Count(p => p.Status == "Active").ToString() : "—";
            txtInactive.Text = dataAvailable ? packages.Count(p => p.Status == "Inactive").ToString() : "—";
            txtResults.Text = dataAvailable ? filtered.Count + " packages found" : "Records unavailable";
            btnNewPackage.IsEnabled = dataAvailable && CanManagePackages();
            UpdateActions();
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            RefreshPackages();
        }

        private void Packages_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ready) UpdateActions();
        }

        private void UpdateActions()
        {
            Package selected = dgPackages.SelectedItem as Package;
            bool enabled = dataAvailable && CanManagePackages() && selected != null;
            btnEdit.IsEnabled = enabled;
            btnStatus.IsEnabled = enabled;
            bool activate = selected != null && selected.Status == "Inactive";
            btnStatus.Content = activate ? "Activate" : "Deactivate";
            btnStatus.Background = new SolidColorBrush(activate
                ? Color.FromRgb(227, 243, 230) : Color.FromRgb(253, 229, 229));
        }

        private void SetCategoryOptions(string value)
        {
            var categories = new List<string> { "A", "B" };
            categories.AddRange(packages.Select(p => p.VehicleCategory));
            cmbCategory.ItemsSource = categories.Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c.Trim().ToUpperInvariant()).Distinct().OrderBy(c => c).ToList();
            cmbCategory.SelectedIndex = -1;
            cmbCategory.Text = value ?? "";
        }

        private void NewPackage_Click(object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages() || !dataAvailable) return;
            editingPackage = null;
            txtEditorTitle.Text = "New Package";
            txtPackageName.Clear();
            SetCategoryOptions("");
            cmbTransmission.SelectedIndex = 0;
            txtFee.Clear();
            txtTheory.Clear();
            txtPractical.Clear();
            txtDescription.Clear();
            ShowEditor();
        }

        private void EditPackage_Click(object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages() || !dataAvailable) return;
            Package selected = dgPackages.SelectedItem as Package;
            if (selected == null) return;
            editingPackage = selected;
            txtEditorTitle.Text = "Edit Package";
            txtPackageName.Text = selected.PackageName;
            SetCategoryOptions(selected.VehicleCategory);
            cmbTransmission.SelectedIndex = selected.Transmission == "Manual" ? 0 : 1;
            txtFee.Text = selected.PackageFee.ToString("0.00", CultureInfo.CurrentCulture);
            txtTheory.Text = selected.TheoryLessons.ToString();
            txtPractical.Text = selected.PracticalLessons.ToString();
            txtDescription.Text = selected.Description ?? "";
            ShowEditor();
        }

        private void ShowEditor()
        {
            PackageEditor.Visibility = Visibility.Visible;
            PackageEditor.BringIntoView();
            txtPackageName.Focus();
        }

        private Package ReadEditor()
        {
            decimal fee;
            int theory, practical;
            string name = txtPackageName.Text.Trim();
            string category = cmbCategory.Text.Trim().ToUpperInvariant();
            string transmission = (cmbTransmission.SelectedItem as ComboBoxItem)?.Content.ToString();
            string description = txtDescription.Text.Trim();
            if (name.Length == 0 || name.Length > 150)
                throw new ArgumentException("Enter a package name (1–150 characters).");
            if (category.Length == 0 || category.Length > 30)
                throw new ArgumentException("Enter a valid vehicle category (1–30 characters).");
            if (transmission != "Manual" && transmission != "Automatic")
                throw new ArgumentException("Select a valid transmission.");
            if (!decimal.TryParse(txtFee.Text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.CurrentCulture, out fee) || fee <= 0m || fee > 99999999.99m || decimal.Round(fee, 2) != fee)
                throw new ArgumentException("Enter a positive fee up to 99999999.99 with at most two decimal places, without grouping separators.");
            if (!int.TryParse(txtTheory.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out theory) || theory < 0)
                throw new ArgumentException("Enter a non-negative whole number for theory lessons.");
            if (!int.TryParse(txtPractical.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out practical) || practical < 0)
                throw new ArgumentException("Enter a non-negative whole number for practical lessons.");
            if (description.Length > 255)
                throw new ArgumentException("Description must be at most 255 characters.");
            return new Package { PackageId = editingPackage == null ? 0 : editingPackage.PackageId,
                PackageName = name, VehicleCategory = category, Transmission = transmission, PackageFee = fee,
                TheoryLessons = theory, PracticalLessons = practical, Description = description,
                Status = editingPackage == null ? "Active" : editingPackage.Status };
        }

        private void SavePackage_Click(object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages() || !dataAvailable) return;
            try
            {
                Package package = ReadEditor();
                if (editingPackage == null)
                    service.RegisterPackage(package);
                else
                    service.UpdatePackage(package);
                CloseEditor();
                LoadPackages();
                MessageBox.Show(dataAvailable ? "Package saved successfully." :
                    "Package saved, but refreshing the list failed. Reopen the page before continuing.");
            }
            catch (ArgumentException ex) { MessageBox.Show(ex.Message, "Validation"); }
            catch (UnauthorizedAccessException ex) { MessageBox.Show(ex.Message, "Access denied"); }
            catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Package update"); CloseEditor(); LoadPackages(); }
            catch (MySqlException) { MessageBox.Show("Unable to confirm the save. Reopen the page and check the record before retrying.", "Database error"); CloseEditor(); LoadPackages(); }
        }

        private void ChangeStatus_Click(object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages() || !dataAvailable) return;
            Package selected = dgPackages.SelectedItem as Package;
            if (selected == null) return;
            string next = selected.Status == "Active" ? "Inactive" : "Active";
            string action = next == "Active" ? "Activate" : "Deactivate";
            if (MessageBox.Show(action + " this package?", "Confirm status change", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                service.ChangePackageStatus(selected.PackageId, selected.Status, next);
                CloseEditor();
                LoadPackages();
            }
            catch (UnauthorizedAccessException ex) { MessageBox.Show(ex.Message, "Access denied"); }
            catch (ArgumentException ex) { MessageBox.Show(ex.Message, "Validation"); }
            catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Status change"); CloseEditor(); LoadPackages(); }
            catch (MySqlException) { MessageBox.Show("Unable to confirm the status change. Reopen the page and check the record before retrying.", "Database error"); CloseEditor(); LoadPackages(); }
        }

        private void CloseEditor()
        {
            editingPackage = null;
            PackageEditor.Visibility = Visibility.Collapsed;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            CloseEditor();
        }
    }
}
