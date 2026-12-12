using DSMS.Helpers;
using DSMS.Models;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class MyStudentsView : UserControl
    {
        public MyStudentsView()
        {
            InitializeComponent();
        }

        private bool CanViewStudents()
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

            if (!CanViewStudents())
            {
                PageContent.Visibility =
                    Visibility.Collapsed;

                dgStudents.ItemsSource = null;

                return;
            }

            PageContent.Visibility =
                Visibility.Visible;

            LoadStudentPreview();
        }

        private void LoadStudentPreview()
        {
            dgStudents.ItemsSource =
                new List<Student>();

            txtTotal.Text = "—";

            txtActive.Text = "—";

            txtUpcoming.Text = "—";

            txtSearch.IsEnabled = false;

            txtNotice.Text =
                "Assigned student records will be available " +
                "after Lesson Booking database integration.";
        }
    }
}