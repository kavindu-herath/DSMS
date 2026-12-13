using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;

namespace DSMS.Views
{
    public partial class ExaminationsView : UserControl
    {
        public ExaminationsView()
        {
            InitializeComponent();
        }

        private bool CanViewExaminations()
        {
            User user = Session.CurrentUser;

            if (user == null)
            {
                return false;
            }

            string role = user.GetRole();

            if (role == "Instructor")
            {
                InstructorUser instructor = user as InstructorUser;

                return instructor != null && instructor.InstructorId > 0;
            }

            return role == "Admin" || role == "Receptionist";
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                PageContent.Visibility = Visibility.Visible;
                return;
            }

            if (!CanViewExaminations())
            {
                PageContent.Visibility = Visibility.Collapsed;
                dgExaminations.ItemsSource = null;
                return;
            }

            PageContent.Visibility = Visibility.Visible;
            LoadExaminationPreview();
        }

        private void LoadExaminationPreview()
        {
            txtTotalExams.Text = "—";
            txtScheduled.Text = "—";
            txtPassed.Text = "—";
            txtFailed.Text = "—";

            dgExaminations.ItemsSource = null;
            FilterPanel.IsEnabled = false;
            btnNewExam.IsEnabled = false;
            btnRefresh.IsEnabled = false;
            btnViewDetails.IsEnabled = false;
            btnReschedule.IsEnabled = false;
            btnExamResult.IsEnabled = false;
            btnCancelExam.IsEnabled = false;

            txtNotice.Text = "Examination database integration is pending.";
        }
    }
}
