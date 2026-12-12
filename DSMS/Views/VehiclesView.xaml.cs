using DSMS.Helpers;
using DSMS.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class VehiclesView : UserControl
    {
        // Temporary UI sample data only. Replace this with VehicleService in the next phase.
        private List<Vehicle> vehicles = new List<Vehicle>();

        private readonly VehicleService vehicleService = new VehicleService();
        private bool initialized;
        private bool refreshing;
        private Vehicle editingVehicle;
        private bool statusOnly;
        private int nextId = 1;

        public VehiclesView()
        {
            InitializeComponent();
        }

        private bool CanView()
        {
            return Session.CurrentUser != null &&
                (Session.CurrentUser.GetRole() == "Admin" || Session.CurrentUser.GetRole() == "Receptionist");
        }

        private bool CanEdit()
        {
            return false;
        }

        private void UserControl_Loaded(
     object sender, RoutedEventArgs e)
        {
            if (!CanView())
            {
                IsEnabled = false;
                return;
            }

            if (initialized)
            {
                return;
            }

            LoadVehicles();
        }
        private void LoadVehicles()
        {
            try
            {
                vehicles = vehicleService.GetAllVehicles();

                initialized = true;

                btnAdd.IsEnabled = CanEdit();

                RefreshView();

                txtDataNotice.Text =
                    "Vehicle records loaded from database.";
            }
            catch (Exception)
            {
                vehicles.Clear();

                initialized = false;

                RefreshView();

                txtTotal.Text = "—";
                txtAvailable.Text = "—";
                txtMaintenance.Text = "—";
                txtInactive.Text = "—";

                btnAdd.IsEnabled = false;
                btnEdit.IsEnabled = false;
                btnStatus.IsEnabled = false;

                txtResults.Text = "Records unavailable";

                txtDataNotice.Text =
                    "Unable to load vehicle records.";

                MessageBox.Show(
                    "Unable to load vehicles. Check the database connection.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void AddSample(string registration, string brand, string model,
            string category, string transmission, string status)
        {
            vehicles.Add(new Vehicle
            {
                VehicleId = nextId++,
                RegistrationNumber = registration,
                Brand = brand,
                Model = model,
                VehicleCategory = category,
                Transmission = transmission,
                Status = status
            });
        }

        private void RefreshView()
        {
            refreshing = true;
            txtTotal.Text = vehicles.Count.ToString("D2");
            txtAvailable.Text = vehicles.Count(v => v.Status == "Available").ToString("D2");
            txtMaintenance.Text = vehicles.Count(v => v.Status == "Maintenance").ToString("D2");
            txtInactive.Text = vehicles.Count(v => v.Status == "Inactive").ToString("D2");

            string previousCategory = cmbCategoryFilter.SelectedItem as string;
            List<string> categories = new List<string> { "All categories" };
            categories.AddRange(vehicles.Select(v => v.VehicleCategory).Distinct().OrderBy(c => c));
            cmbCategoryFilter.ItemsSource = categories;
            cmbCategoryFilter.SelectedItem = categories.Contains(previousCategory) ? previousCategory : "All categories";
            refreshing = false;
            ApplyFilters();
        }

        private static string ComboValue(ComboBox combo)
        {
            ComboBoxItem item = combo.SelectedItem as ComboBoxItem;
            return item == null ? string.Empty : Convert.ToString(item.Content);
        }

        private static void SelectComboValue(ComboBox combo, string value)
        {
            foreach (ComboBoxItem item in combo.Items)
            {
                if (Convert.ToString(item.Content) == value)
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            combo.SelectedIndex = -1;
        }

        private static bool Matches(string text, string search)
        {
            return (text ?? string.Empty).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (initialized && !refreshing) ApplyFilters();
        }

        private void ApplyFilters()
        {
            if (!CanView()) return;
            string search = txtSearchVehicles.Text.Trim();
            string category = cmbCategoryFilter.SelectedItem as string ?? "All categories";
            string status = ComboValue(cmbStatusFilter);
            var filtered = vehicles.Where(v =>
                (Matches(v.RegistrationNumber, search) || Matches(v.Brand, search) || Matches(v.Model, search)) &&
                (category == "All categories" || v.VehicleCategory == category) &&
                (status == "All statuses" || status == string.Empty || v.Status == status)).ToList();

            CloseEditor();
            dgVehicles.SelectedItem = null;
            dgVehicles.ItemsSource = filtered;
            btnEdit.IsEnabled = false;
            btnStatus.IsEnabled = false;
            txtResults.Text = filtered.Count + " vehicle(s)";
        }

        private void Vehicles_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!initialized) return;
            CloseEditor();
            bool selected = dgVehicles.SelectedItem is Vehicle;
            btnEdit.IsEnabled = CanEdit() && selected;
            btnStatus.IsEnabled = CanEdit() && selected;
        }

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            dgVehicles.SelectedItem = null;
            editingVehicle = null;
            statusOnly = false;
            DetailFields.Visibility = Visibility.Visible;
            txtEditorTitle.Text = "Register Vehicle";
            txtEditorHint.Text = "Add a temporary vehicle record for UI testing.";
            txtRegistrationNumber.Clear();
            txtBrand.Clear();
            txtModel.Clear();
            txtVehicleCategory.Clear();
            cmbTransmission.SelectedIndex = 0;
            cmbStatus.SelectedIndex = 0;
            cmbStatus.IsEnabled = true;
            btnSave.Content = "Save Vehicle";
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
            txtRegistrationNumber.Focus();
        }

        private void Edit_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            Vehicle selected = dgVehicles.SelectedItem as Vehicle;
            if (selected == null) return;
            editingVehicle = selected;
            statusOnly = false;
            DetailFields.Visibility = Visibility.Visible;
            txtEditorTitle.Text = "Edit Vehicle";
            txtEditorHint.Text = "Update vehicle details. Use Change Status to update fleet status.";
            txtRegistrationNumber.Text = selected.RegistrationNumber;
            txtBrand.Text = selected.Brand;
            txtModel.Text = selected.Model;
            txtVehicleCategory.Text = selected.VehicleCategory;
            SelectComboValue(cmbTransmission, selected.Transmission);
            SelectComboValue(cmbStatus, selected.Status);
            cmbStatus.IsEnabled = false;
            btnSave.Content = "Save Changes";
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
        }

        private void Status_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            Vehicle selected = dgVehicles.SelectedItem as Vehicle;
            if (selected == null) return;
            editingVehicle = selected;
            statusOnly = true;
            DetailFields.Visibility = Visibility.Collapsed;
            txtEditorTitle.Text = "Change Vehicle Status";
            txtEditorHint.Text = selected.RegistrationNumber + " - Current status: " + selected.Status;
            SelectComboValue(cmbStatus, selected.Status);
            cmbStatus.IsEnabled = true;
            btnSave.Content = "Update Status";
            Editor.Visibility = Visibility.Visible;
            Editor.BringIntoView();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit() || Editor.Visibility != Visibility.Visible) return;
            string status = ComboValue(cmbStatus);
            if (status != "Available" && status != "Maintenance" && status != "Inactive")
            {
                ShowValidation("Select a valid status.");
                return;
            }

            if (statusOnly)
            {
                if (editingVehicle == null) return;
                if (editingVehicle.Status == status)
                {
                    CloseEditor();
                    return;
                }
                if (MessageBox.Show("Change this sample vehicle's status to " + status + "?",
                    "Confirm Status", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                editingVehicle.Status = status;
            }
            else
            {
                string registration = txtRegistrationNumber.Text.Trim().ToUpperInvariant();
                string brand = txtBrand.Text.Trim();
                string model = txtModel.Text.Trim();
                string category = txtVehicleCategory.Text.Trim().ToUpperInvariant();
                string transmission = ComboValue(cmbTransmission);
                if (registration.Length == 0 || brand.Length == 0 || model.Length == 0 || category.Length == 0)
                {
                    ShowValidation("Complete all vehicle details.");
                    return;
                }
                if (transmission != "Manual" && transmission != "Automatic")
                {
                    ShowValidation("Select a valid transmission.");
                    return;
                }
                if (vehicles.Any(v => v != editingVehicle && string.Equals(v.RegistrationNumber,
                    registration, StringComparison.OrdinalIgnoreCase)))
                {
                    ShowValidation("A sample vehicle with this registration already exists.");
                    return;
                }
                if (editingVehicle == null)
                    AddSample(registration, brand, model, category, transmission, status);
                else
                {
                    editingVehicle.RegistrationNumber = registration;
                    editingVehicle.Brand = brand;
                    editingVehicle.Model = model;
                    editingVehicle.VehicleCategory = category;
                    editingVehicle.Transmission = transmission;
                }
            } 
            CloseEditor();
            RefreshView();
        }

        private void ShowValidation(string message)
        {
            MessageBox.Show(message, "Validation", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            CloseEditor();
        }

        private void CloseEditor()
        {
            Editor.Visibility = Visibility.Collapsed;
            editingVehicle = null;
            statusOnly = false;
        }
    }
}
