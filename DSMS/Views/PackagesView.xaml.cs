
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Models;
using DSMS.Helpers;

namespace DSMS.Views
{
    public partial class PackagesView : UserControl
    {
        private readonly List<Package> packages =
            new List<Package>();

        private Package editingPackage;

        private bool isAdmin;

        public PackagesView()
        {
            InitializeComponent();

            if (!Session.IsLoggedIn())
            {
                IsEnabled = false;
                return;
            }

            string role = Session.CurrentUser.GetRole();

            if (role != "Admin" &&
                role != "Receptionist")
            {
                IsEnabled = false;
                return;
            }

            isAdmin = role == "Admin";

            ConfigurePermissions();

            LoadSampleData();

            RefreshPackages();
        }

        private void ConfigurePermissions()
        {
            Visibility visibility = isAdmin
                ? Visibility.Visible
                : Visibility.Collapsed;

            btnNewPackage.Visibility = visibility;
            btnEdit.Visibility = visibility;
            btnStatus.Visibility = visibility;
        }

        // Temporary sample data for UI testing

        private void LoadSampleData()
        {
            packages.Add(new Package
            {
                PackageId = 1,
                PackageName = "Light Vehicle Package",
                VehicleCategory = "B",
                Transmission = "Manual",
                PackageFee = 45000,
                TheoryLessons = 10,
                PracticalLessons = 20,
                Description = "Light vehicle training",
                Status = "Active"
            });

            packages.Add(new Package
            {
                PackageId = 2,
                PackageName = "Automatic Car Package",
                VehicleCategory = "B",
                Transmission = "Automatic",
                PackageFee = 50000,
                TheoryLessons = 10,
                PracticalLessons = 20,
                Description = "Automatic vehicle training",
                Status = "Active"
            });

            packages.Add(new Package
            {
                PackageId = 3,
                PackageName = "Motorcycle Package",
                VehicleCategory = "A",
                Transmission = "Manual",
                PackageFee = 18000,
                TheoryLessons = 5,
                PracticalLessons = 10,
                Description = "Motorcycle training",
                Status = "Inactive"
            });
        }

        private void RefreshPackages()
        {
            if (dgPackages == null ||
                txtSearch == null ||
                cmbStatusFilter == null)
            {
                return;
            }

            string keyword = txtSearch.Text.Trim();

            ComboBoxItem selectedStatus =
                cmbStatusFilter.SelectedItem as ComboBoxItem;

            string status = selectedStatus == null
                ? "All Status"
                : selectedStatus.Content.ToString();

            List<Package> filteredPackages = packages
                .Where(p =>
                    (p.PackageName.IndexOf(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) >= 0
                    ||
                    p.VehicleCategory.IndexOf(
                        keyword,
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    &&
                    (status == "All Status" ||
                     p.Status == status))
                .ToList();

            dgPackages.ItemsSource = filteredPackages;

            txtTotal.Text = packages.Count.ToString();

            txtActive.Text = packages
                .Count(p => p.Status == "Active")
                .ToString();

            txtInactive.Text = packages
                .Count(p => p.Status == "Inactive")
                .ToString();

            txtResults.Text =
                filteredPackages.Count + " packages found";
        }

        private void Search_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            RefreshPackages();
        }

        private void Filter_Changed(
            object sender, SelectionChangedEventArgs e)
        {
            RefreshPackages();
        }

        private bool CanManagePackages()
        {
            return Session.IsLoggedIn() &&
                   Session.CurrentUser.GetRole() == "Admin";
        }

        private void NewPackage_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages())
                return;

            editingPackage = null;

            txtEditorTitle.Text = "New Package";

            txtPackageName.Clear();
            txtCategory.Clear();
            txtFee.Clear();
            txtTheory.Clear();
            txtPractical.Clear();
            txtDescription.Clear();

            cmbTransmission.SelectedIndex = 0;

            PackageEditor.Visibility = Visibility.Visible;
            PackageEditor.BringIntoView();
        }

        private void EditPackage_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages())
                return;

            Package selected =
                dgPackages.SelectedItem as Package;

            if (selected == null)
            {
                MessageBox.Show("Please select a package.");
                return;
            }

            editingPackage = selected;

            txtEditorTitle.Text = "Edit Package";

            txtPackageName.Text = selected.PackageName;
            txtCategory.Text = selected.VehicleCategory;
            txtFee.Text = selected.PackageFee.ToString();
            txtTheory.Text = selected.TheoryLessons.ToString();
            txtPractical.Text =
                selected.PracticalLessons.ToString();

            txtDescription.Text = selected.Description;

            cmbTransmission.SelectedIndex =
                selected.Transmission == "Manual" ? 0 : 1;

            PackageEditor.Visibility = Visibility.Visible;
            PackageEditor.BringIntoView();
        }

        private void SavePackage_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages())
                return;

            decimal fee;
            int theory;
            int practical;

            if (string.IsNullOrWhiteSpace(txtPackageName.Text) ||
                string.IsNullOrWhiteSpace(txtCategory.Text))
            {
                MessageBox.Show(
                    "Please enter package name and category.");
                return;
            }

            if (!decimal.TryParse(txtFee.Text, out fee) ||
                fee <= 0)
            {
                MessageBox.Show("Enter a valid package fee.");
                return;
            }

            if (!int.TryParse(txtTheory.Text, out theory) ||
                theory < 0)
            {
                MessageBox.Show(
                    "Enter a valid theory lesson count.");
                return;
            }

            if (!int.TryParse(txtPractical.Text, out practical) ||
                practical < 0)
            {
                MessageBox.Show(
                    "Enter a valid practical lesson count.");
                return;
            }

            ComboBoxItem transmission =
                cmbTransmission.SelectedItem as ComboBoxItem;

            if (transmission == null)
            {
                MessageBox.Show("Select transmission.");
                return;
            }

            bool isNew = editingPackage == null;

            Package package = editingPackage ?? new Package();

            package.PackageName =
                txtPackageName.Text.Trim();

            package.VehicleCategory =
                txtCategory.Text.Trim().ToUpper();

            package.Transmission =
                transmission.Content.ToString();

            package.PackageFee = fee;
            package.TheoryLessons = theory;
            package.PracticalLessons = practical;

            package.Description =
                txtDescription.Text.Trim();

            if (isNew)
            {
                package.PackageId = packages.Count == 0
                    ? 1
                    : packages.Max(p => p.PackageId) + 1;

                package.Status = "Active";

                packages.Add(package);
            }

            editingPackage = null;

            PackageEditor.Visibility = Visibility.Collapsed;

            RefreshPackages();

            MessageBox.Show(
                "Package saved for UI testing.");
        }

        private void ChangeStatus_Click(
            object sender, RoutedEventArgs e)
        {
            if (!CanManagePackages())
                return;

            Package selected =
                dgPackages.SelectedItem as Package;

            if (selected == null)
            {
                MessageBox.Show("Please select a package.");
                return;
            }

            MessageBoxResult result = MessageBox.Show(
                "Do you want to change the package status?",
                "Confirm Status Change",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            selected.Status = selected.Status == "Active"
                ? "Inactive"
                : "Active";

            RefreshPackages();
        }

        private void Cancel_Click(
            object sender, RoutedEventArgs e)
        {
            editingPackage = null;

            PackageEditor.Visibility = Visibility.Collapsed;
        }
    }
}
