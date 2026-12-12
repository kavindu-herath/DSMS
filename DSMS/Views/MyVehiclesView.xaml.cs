using DSMS.Helpers;
using DSMS.Models;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class MyVehiclesView : UserControl
    {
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

            LoadVehiclePreview();
        }

        private void LoadVehiclePreview()
        {
            dgVehicles.ItemsSource =
                new List<Vehicle>();

            txtTotal.Text = "—";

            txtAvailable.Text = "—";

            txtMaintenance.Text = "—";

            txtSearch.IsEnabled = false;

            txtNotice.Text =
                "Assigned vehicle records will be available " +
                "after Lesson Booking database integration.";
        }
    }
}