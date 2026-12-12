using DSMS.Helpers;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class MyScheduleView : UserControl
    {
        public MyScheduleView()
        {
            InitializeComponent();
        }

        private bool CanViewSchedule()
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

            if (!CanViewSchedule())
            {
                PageContent.Visibility =
                    Visibility.Collapsed;

                dgSchedule.ItemsSource = null;

                return;
            }

            PageContent.Visibility =
                Visibility.Visible;

            LoadSchedulePreview();
        }

        private void LoadSchedulePreview()
        {
            dgSchedule.ItemsSource = null;

            txtToday.Text = "—";

            txtUpcoming.Text = "—";

            txtCompleted.Text = "—";

            txtCancelled.Text = "—";

            dpLessonDate.IsEnabled = false;

            cmbLessonType.IsEnabled = false;

            cmbStatus.IsEnabled = false;

            txtNotice.Text =
                "Your assigned lesson schedule will be available " +
                "after Lesson Booking database integration.";
        }
    }
}