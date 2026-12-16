using System;
using System.ComponentModel;
using System.Windows;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;

namespace DSMS.Views
{
    public partial class StudentHistoryWindow : Window
    {
        private readonly StudentHistoryService service =
            new StudentHistoryService();

        private readonly int studentId;

        private readonly User pageUser;

        private bool loading;


        // Constructor

        public StudentHistoryWindow(int studentId)
        {
            InitializeComponent();

            this.studentId = studentId;

            pageUser = Session.CurrentUser;
        }


        // Validate User Permissions

        private bool CanViewHistory()
        {
            if (Session.CurrentUser == null ||
                pageUser == null ||
                !object.ReferenceEquals(
                    Session.CurrentUser, pageUser))
            {
                return false;
            }

            string role =
                Session.CurrentUser.GetRole();

            return role == "Admin" ||
                   role == "Receptionist";
        }


        // Window Loaded

        private void Window_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;

            LoadStudentHistory();
        }


        // Retrieve Student History

        private void LoadStudentHistory()
        {
            if (loading)
                return;

            loading = true;

            btnRefresh.IsEnabled = false;

            ClearHistory();

            txtNotice.Text =
                "Loading student history...";

            try
            {
                if (!CanViewHistory())
                {
                    throw new UnauthorizedAccessException(
                        "Access denied.");
                }

                StudentHistoryData data =
                    service.GetStudentHistory(studentId);

                if (!CanViewHistory())
                {
                    throw new UnauthorizedAccessException(
                        "Session access has changed.");
                }

                DisplayStudentDetails(data);

                DisplaySummary(data);

                DisplayHistoryRecords(data);

                DisplayTrainingProgress(data);

                PageContent.Visibility =
                    Visibility.Visible;

                txtNotice.Text =
                    "Student history loaded successfully.";
            }
            catch (UnauthorizedAccessException ex)
            {
                ClearHistory();

                txtNotice.Text =
                    "Access denied. Please sign in again.";

                LogFailure(ex);

                MessageBox.Show(
                    "You do not have permission to view student history.",
                    "Access Denied",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                Close();
            }
            catch (Exception ex)
            {
                ClearHistory();

                txtNotice.Text =
                    "Unable to load student history. " +
                    "Check the database and select Refresh / Retry.";

                LogFailure(ex);
            }
            finally
            {
                loading = false;

                btnRefresh.IsEnabled =
                    CanViewHistory();
            }
        }


        // Display Student Personal Information

        private void DisplayStudentDetails(
            StudentHistoryData data)
        {
            Student student =
                data.StudentDetails;

            txtStudentName.Text =
                student.FullName;

            txtStudentId.Text =
                "Student ID: " +
                student.StudentId.ToString("D3");

            txtNIC.Text =
                "NIC: " +
                DisplayValue(student.NIC);

            txtPhone.Text =
                "Phone: " +
                DisplayValue(student.Phone);

            txtRegistered.Text =
                "Registered: " +
                student.RegistrationDate
                    .ToString("dd MMM yyyy");

            txtStudentStatus.Text =
                DisplayValue(student.Status);

            txtDOB.Text =
                "Date of Birth: " +
                student.DateOfBirth
                    .ToString("dd MMM yyyy");

            txtGender.Text =
                "Gender: " +
                DisplayValue(student.Gender);

            txtEmail.Text =
                "Email: " +
                DisplayValue(student.Email);

            txtAddress.Text =
                "Address: " +
                DisplayValue(student.Address);
        }


        // Display Summary Cards

        private void DisplaySummary(
            StudentHistoryData data)
        {
            txtTotalEnrollments.Text =
                data.TotalEnrollments.ToString("D2");

            txtCompletedLessons.Text =
                data.CompletedLessons.ToString("D2");

            txtTotalPaid.Text =
                FormatMoney(data.TotalPaid);

            txtOutstanding.Text =
                FormatMoney(data.OutstandingAmount);

            txtTotalFee.Text =
                FormatMoney(data.TotalFee);

            txtActivePaid.Text =
                FormatMoney(data.ActiveEnrollmentPaid);

            txtPaymentBalance.Text =
                FormatMoney(data.OutstandingAmount);
        }


        // Display History DataGrids

        private void DisplayHistoryRecords(StudentHistoryData data)
        {
            dgEnrollments.ItemsSource =
                data.Enrollments;

            dgLessons.ItemsSource =
                data.Lessons;

            dgPayments.ItemsSource =
                data.Payments;

            dgExaminations.ItemsSource =
                data.Examinations;

            txtTotalExams.Text =
                data.TotalExaminations.ToString("D2");

            txtPassedExams.Text =
                data.PassedExaminations.ToString("D2");

            txtFailedExams.Text =
                data.FailedExaminations.ToString("D2");

            txtScheduledExams.Text =
                data.ScheduledExaminations.ToString("D2");

            txtExamBreakdown.Text =
                "Absent: " +
                data.AbsentExaminations +

                " | Cancelled: " +
                data.CancelledExaminations;

            txtExamHistoryNotice.Text =
                data.TotalExaminations == 0
                    ? "No examination records found."
                    : data.TotalExaminations +
                      " examination record(s) found.";
        }



        // Display Training Progress

        private void DisplayTrainingProgress(
            StudentHistoryData data)
        {
            double theoryPercentage =
                CalculatePercentage(
                    data.CompletedTheoryLessons,
                    data.RequiredTheoryLessons);

            double practicalPercentage =
                CalculatePercentage(
                    data.CompletedPracticalLessons,
                    data.RequiredPracticalLessons);

            txtTheoryProgress.Text =
                data.CompletedTheoryLessons +
                " / " +
                data.RequiredTheoryLessons +
                " completed | Remaining: " +
                data.RemainingTheoryLessons;

            txtPracticalProgress.Text =
                data.CompletedPracticalLessons +
                " / " +
                data.RequiredPracticalLessons +
                " completed | Remaining: " +
                data.RemainingPracticalLessons;

            pbTheory.Value =
                theoryPercentage;

            pbPractical.Value =
                practicalPercentage;

            pbOverall.Value =
                data.TrainingProgress;

            txtOverallProgress.Text =
                data.ActiveEnrollments == 0
                    ? "No active courses"
                    : data.RequiredTheoryLessons == 0 &&
                      data.RequiredPracticalLessons == 0
                        ? "No lessons required"
                        : data.TrainingProgress.ToString("0.##") +
                          "% Completed";
        }


        // Calculate Training Percentage

        private double CalculatePercentage(
            int completed,
            int required)
        {
            if (required <= 0)
                return 0;

            return Math.Max(
                0,
                Math.Min(
                    100,
                    completed * 100.0 / required));
        }


        // Format Currency

        private string FormatMoney(decimal amount)
        {
            return "LKR " +
                amount.ToString("N2");
        }


        // Handle Empty Values

        private string DisplayValue(string value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? "—"
                : value;
        }


        // Clear Existing History

        private void ClearHistory()
        {
            PageContent.Visibility =
                Visibility.Collapsed;

            dgEnrollments.ItemsSource = null;
            dgLessons.ItemsSource = null;
            dgPayments.ItemsSource = null;
            dgExaminations.ItemsSource = null;

            txtTotalExams.Text = "—";
            txtPassedExams.Text = "—";
            txtFailedExams.Text = "—";
            txtScheduledExams.Text = "—";

            txtExamBreakdown.Text =
                "Absent: — | Cancelled: —";

            txtExamHistoryNotice.Text =
                "Examination records unavailable.";

            txtStudentName.Text = "—";
            txtStudentId.Text = "Student ID: —";
            txtNIC.Text = "NIC: —";
            txtPhone.Text = "Phone: —";
            txtRegistered.Text = "Registered: —";
            txtStudentStatus.Text = "—";

            txtDOB.Text = "Date of Birth: —";
            txtGender.Text = "Gender: —";
            txtEmail.Text = "Email: —";
            txtAddress.Text = "Address: —";

            txtTotalEnrollments.Text = "—";
            txtCompletedLessons.Text = "—";
            txtTotalPaid.Text = "—";
            txtOutstanding.Text = "—";

            txtTotalFee.Text = "—";
            txtActivePaid.Text = "—";
            txtPaymentBalance.Text = "—";

            txtTheoryProgress.Text = "—";
            txtPracticalProgress.Text = "—";
            txtOverallProgress.Text = "—";

            pbTheory.Value = 0;
            pbPractical.Value = 0;
            pbOverall.Value = 0;
        }


        // Refresh / Retry Button

        private void Refresh_Click(
            object sender,
            RoutedEventArgs e)
        {
            LoadStudentHistory();
        }


        // Close Button

        private void Close_Click(
            object sender,
            RoutedEventArgs e)
        {
            Close(); 
        }


        // Clear Data When Window Closes

        protected override void OnClosed(EventArgs e)
        {
            ClearHistory();

            base.OnClosed(e);
        }


        // Safe Diagnostic Logging

        private void LogFailure(Exception ex)
        {
            try
            {
                System.Diagnostics.Trace.TraceError(
                    "[Student History] UTC={0}; " +
                    "ExceptionType={1}; HResult={2}",
                    DateTime.UtcNow.ToString("o"),
                    ex.GetType().Name,
                    ex.HResult);
            }
            catch
            {
                // Logging must not interrupt error handling.
            }
        }
    }
}
