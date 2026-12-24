using DSMS.Helpers;
using DSMS.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class VehiclesView : UserControl
    {

        private List<Vehicle> vehicles = new List<Vehicle>();

        private readonly VehicleService vehicleService = new VehicleService();
        private bool initialized;
        private bool refreshing;
        private Vehicle editingVehicle;
        private bool statusOnly;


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
            return initialized &&
                   Session.CurrentUser != null &&
                   Session.CurrentUser.GetRole() == "Admin";
        }

        private static void LogTechnicalError(string operation, Exception ex)
        {
            try
            {
                Trace.TraceError("VehiclesView {0} failed: {1}", operation, ex);
            }
            catch
            {
                // Logging must not interrupt error handling.
            }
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
            catch (Exception ex)
            {
                LogTechnicalError("Load vehicles", ex);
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
                    "Unable to load vehicle records. Please refresh and try again.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            if (!CanView())
            {
                return;
            }

            btnRefresh.IsEnabled = false;
            txtDataNotice.Text = "Refreshing vehicle records...";

            try
            {
                initialized = false;
                LoadVehicles();
            }
            finally
            {
                btnRefresh.IsEnabled = true;
            }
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

        private void Vehicles_SelectionChanged(
    object sender, SelectionChangedEventArgs e)
        {
            if (!initialized)
            {
                return;
            }

            CloseEditor();

            bool selected =
                dgVehicles.SelectedItem is Vehicle;

            btnEdit.IsEnabled =
                CanEdit() && selected;

            btnStatus.IsEnabled =
                CanEdit() && selected;
        }
        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (!CanEdit()) return;
            dgVehicles.SelectedItem = null;
            editingVehicle = null;
            statusOnly = false;
            DetailFields.Visibility = Visibility.Visible;
            txtEditorTitle.Text = "Register Vehicle";
            txtEditorHint.Text = "Enter vehicle details to register a new vehicle.";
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

        private void Status_Click(
    object sender, RoutedEventArgs e)
        {
            if (!CanEdit())
            {
                return;
            }

            Vehicle selected =
                dgVehicles.SelectedItem as Vehicle;

            if (selected == null)
            {
                return;
            }

            editingVehicle = selected;

            statusOnly = true;

            DetailFields.Visibility =
                Visibility.Collapsed;

            txtEditorTitle.Text =
                "Change Vehicle Status";

            txtEditorHint.Text =
                selected.RegistrationNumber +
                " - Current status: " +
                selected.Status;

            SelectComboValue(
                cmbStatus, selected.Status);

            cmbStatus.IsEnabled = true;

            btnSave.Content =
                "Update Status";

            Editor.Visibility =
                Visibility.Visible;

            Editor.BringIntoView();
        }

        private void Save_Click(
     object sender, RoutedEventArgs e)
        {
            if (!CanEdit() ||
                Editor.Visibility != Visibility.Visible)
            {
                return;
            }

            try
            {
                // Change Vehicle Status

                if (statusOnly)
                {
                    if (editingVehicle == null)
                    {
                        return;
                    }

                    string newStatus =
                        ComboValue(cmbStatus);

                    if (newStatus == editingVehicle.Status)
                    {
                        ShowValidation(
                            "Select a different status.");

                        return;
                    }

                    MessageBoxResult result =
                        MessageBox.Show(
                            "Change vehicle status to " +
                            newStatus + "?",
                            "Confirm Status Change",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);

                    if (result != MessageBoxResult.Yes)
                    {
                        return;
                    }

                    vehicleService.ChangeVehicleStatus(
                        editingVehicle.VehicleId,
                        editingVehicle.Status,
                        newStatus);

                    MessageBox.Show(
                        "Vehicle status updated successfully.",
                        "Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    CloseEditor();

                    LoadVehicles();

                    return;
                }


                // Register or Edit Vehicle

                Vehicle vehicle = new Vehicle
                {
                    VehicleId = editingVehicle == null
                        ? 0
                        : editingVehicle.VehicleId,

                    RegistrationNumber =
                        txtRegistrationNumber.Text,

                    Brand =
                        txtBrand.Text,

                    Model =
                        txtModel.Text,

                    VehicleCategory =
                        txtVehicleCategory.Text,

                    Transmission =
                        ComboValue(cmbTransmission),

                    Status = editingVehicle == null
                        ? ComboValue(cmbStatus)
                        : editingVehicle.Status
                };

                if (editingVehicle == null)
                {
                    vehicleService.RegisterVehicle(vehicle);

                    MessageBox.Show(
                        "Vehicle registered successfully.",
                        "Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    vehicleService.UpdateVehicle(vehicle);

                    MessageBox.Show(
                        "Vehicle updated successfully.",
                        "Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                CloseEditor();

                LoadVehicles();
            }
            catch (ArgumentException ex)
            {
                ShowValidation(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                ShowValidation(ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                ShowValidation(ex.Message);
            }
            catch (Exception ex)
            {
                LogTechnicalError("Save vehicle", ex);
                MessageBox.Show(
                    "Unable to save vehicle changes. Please check the details and try again.",
                    "Database Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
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

