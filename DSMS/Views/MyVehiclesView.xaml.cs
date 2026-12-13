using DSMS.Helpers;
using DSMS.Models;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System;
using DSMS.Services;
using MySql.Data.MySqlClient;
using System.Linq;

namespace DSMS.Views
{
    public partial class MyVehiclesView : UserControl
    {

        private readonly VehicleService vehicleService =
            new VehicleService();

        private List<Vehicle> vehicles =
            new List<Vehicle>();

        private bool dataAvailable;

        public MyVehiclesView()
        {
            InitializeComponent();
        }

        private bool CanViewVehicles()
        {
            return Session.CurrentUser != null &&
                   Session.CurrentUser.GetRole() == "Instructor";
        }

        private void UserControl_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                return;
            }

            if (!CanViewVehicles())
            {
                PageContent.Visibility =
                    Visibility.Collapsed;

                dgVehicles.ItemsSource = null;

                return;
            }

            PageContent.Visibility =
                Visibility.Visible;

            LoadAssignedVehicles();
        }

        private void FilterVehicles()
{
    if (!dataAvailable)
        return;

    string keyword =
        txtSearch.Text.Trim();

    dgVehicles.ItemsSource =
        vehicles.Where(v =>
            (v.RegistrationNumber ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||

            (v.Brand ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||

            (v.Model ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||

            (v.VehicleCategory ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||

            (v.Transmission ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0 ||

            (v.Status ?? "")
                .IndexOf(keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0
        ).ToList();
}

private void Search_TextChanged(
    object sender,
    TextChangedEventArgs e)
{
    if (!dataAvailable)
        return;

    FilterVehicles();
}

        private void UpdateSummaryCards()
{
    if (!dataAvailable)
    {
        txtTotal.Text = "—";
        txtAvailable.Text = "—";
        txtMaintenance.Text = "—";

        return;
    }

    txtTotal.Text =
        vehicles.Count.ToString();

    txtAvailable.Text =
        vehicles.Count(v =>
            v.Status == "Available")
        .ToString();

    txtMaintenance.Text =
        vehicles.Count(v =>
            v.Status == "Maintenance")
        .ToString();
}

        private void Refresh_Click(
    object sender,
    RoutedEventArgs e)
{
    if (!CanViewVehicles())
    {
        dataAvailable = false;

        vehicles.Clear();

        dgVehicles.ItemsSource = null;

        txtSearch.IsEnabled = false;

        UpdateSummaryCards();

        PageContent.Visibility =
            Visibility.Collapsed;

        return;
    }

    LoadAssignedVehicles();
}

        private void LoadAssignedVehicles()
{
    dataAvailable = false;
    UpdateSummaryCards();

    vehicles.Clear();

    dgVehicles.ItemsSource = null;

    txtSearch.IsEnabled = false;

    try
    {
        vehicles =
            vehicleService.GetMyAssignedVehicles();

        dgVehicles.ItemsSource = vehicles;

        dataAvailable = true;

        txtSearch.IsEnabled = true;

            FilterVehicles();

            UpdateSummaryCards();

        txtNotice.Text =
            vehicles.Count == 0
                ? "No assigned vehicles found."
                : "Assigned vehicles loaded successfully.";
    }
    catch (UnauthorizedAccessException)
    {
        PageContent.Visibility =
            Visibility.Collapsed;
    }
    catch (MySqlException)
    {
        txtNotice.Text =
            "Unable to load assigned vehicles. " +
            "Check the database connection.";
    }
    catch (Exception)
    {
        txtNotice.Text =
            "Unable to load vehicle records.";
    }
}
    }
}