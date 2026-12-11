using DSMS.Models;
using DSMS.Services;
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;

namespace DSMS.Views
{
    public partial class MyProfileView : UserControl
    {
        public MyProfileView()
        {
            InitializeComponent();
        }

        private void Profile_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this)) return;
            ProfileContent.Visibility = Visibility.Collapsed;
            txtError.Visibility = Visibility.Collapsed;
            try
            {
                Instructor profile = new InstructorService().GetMyProfile();
                txtName.Text = Display(profile.FullName);
                txtFullName.Text = Display(profile.FullName);
                txtInitials.Text = string.Concat((profile.FullName ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s => char.ToUpperInvariant(s[0])));
                txtId.Text = "Instructor ID: INS-" + profile.InstructorId.ToString("D3");
                txtStatus.Text = Display(profile.Status);
                txtNIC.Text = Display(profile.NIC);
                txtPhone.Text = Display(profile.Phone);
                txtAddress.Text = Display(profile.Address);
                txtLicense.Text = Display(profile.LicenseNumber);
                txtCategory.Text = Display(profile.VehicleCategory);
                txtQualifications.Text = Display(profile.Qualifications);
                txtDays.Text = Display(profile.WorkingDays);
                txtStart.Text = FormatTime(profile.StartTime);
                txtEnd.Text = FormatTime(profile.EndTime);
                ProfileContent.Visibility = Visibility.Visible;
            }
            catch (UnauthorizedAccessException)
            {
                ShowError("You do not have permission to view this profile.");
            }
            catch (InvalidOperationException)
            {
                ShowError("Active instructor profile is unavailable. Please contact the administrator.");
            }
            catch (Exception)
            {
                ShowError("Unable to load your profile. Please try again or contact the administrator.");
            }
        }

        private static string Display(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Not provided" : value;
        }

        private static string FormatTime(TimeSpan value)
        {
            return DateTime.Today.Add(value).ToString("hh:mm tt", CultureInfo.InvariantCulture);
        }

        private void ShowError(string message)
        {
            txtError.Text = message;
            txtError.Visibility = Visibility.Visible;
        }
    }
}
