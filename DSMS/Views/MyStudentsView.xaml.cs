using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace DSMS.Views
{
    public partial class MyStudentsView : UserControl
    {
        private readonly StudentService studentService =
            new StudentService();

        private List<Student> students =
            new List<Student>();

        private bool dataAvailable;
        private readonly System.Windows.Threading.DispatcherTimer
        authorizationTimer =
        new System.Windows.Threading.DispatcherTimer();
        private int upcomingStudentCount;
        private int activeStudentCount;

        public MyStudentsView()
        {
            InitializeComponent();

            authorizationTimer.Interval =
                TimeSpan.FromSeconds(5);

            authorizationTimer.Tick +=
                AuthorizationTimer_Tick;
        }

        private bool CanViewStudents()
        {
            return Session.CurrentUser is InstructorUser &&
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

            authorizationTimer.Stop();

            LoadAssignedStudents();

            if (dataAvailable && IsLoaded)
            {
                authorizationTimer.Start();
            }
        }

        private void ResetStudentData()
        {
            dataAvailable = false;

            activeStudentCount = 0;
            upcomingStudentCount = 0;

            students.Clear();

            dgStudents.ItemsSource = null;

            txtSearch.IsEnabled = false;

            UpdateSummaryCards();
        }

        private void LoadAssignedStudents()
        {
            ResetStudentData();

            try
            {
                if (!CanViewStudents())
                {
                    throw new UnauthorizedAccessException();
                }

                PageContent.Visibility =
                    Visibility.Visible;

                txtNotice.Text =
                    "Loading assigned students...";

                StudentService.AssignedStudentsSnapshot snapshot =
                studentService.GetMyStudentsSnapshot();

                students = snapshot.Students;

                activeStudentCount = snapshot.ActiveCount;

                upcomingStudentCount = snapshot.UpcomingCount;

                dataAvailable = true;

                txtSearch.IsEnabled = true;

                FilterStudents();

                UpdateSummaryCards();

                txtNotice.Text =
                    students.Count == 0
                        ? "No assigned students found."
                        : "Assigned students loaded successfully.";
            }
            catch (UnauthorizedAccessException ex)
            {
                ResetStudentData();

                LogStudentFailure("Authorization", ex);

                PageContent.Visibility =
                    Visibility.Collapsed;

                MessageBox.Show(
                    "Access denied. An active linked instructor account is required.",
                    "Access Denied",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (MySqlException ex)
            {
                ResetStudentData();

                LogStudentFailure("DatabaseLoad", ex);

                txtNotice.Text =
                    "Unable to load assigned students. " +
                    "Check the database connection and try again.";
            }
            catch (Exception ex)
            {
                ResetStudentData();

                LogStudentFailure("UnexpectedLoad", ex);

                txtNotice.Text =
                    "Unable to load student records. " +
                    "Please try again.";
            }
        }

        private void UpdateSummaryCards()
{
    if (!dataAvailable)
    {
        txtTotal.Text = "-";
        txtActive.Text = "-";
        txtUpcoming.Text = "-";

        return;
    }

    txtTotal.Text =
        students.Count.ToString();

    txtActive.Text =
        activeStudentCount.ToString();

    txtUpcoming.Text =
        upcomingStudentCount.ToString();
}

        private void FilterStudents()
        {
            if (!dataAvailable)
                return;

            string search =
                (txtSearch.Text ?? "").Trim();

            dgStudents.ItemsSource =
                students.Where(s =>
                    search.Length == 0 ||
                    s.StudentId.ToString().Contains(search) ||
                    (s.FullName ?? "").IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (s.Phone ?? "").Contains(search) ||
                    (s.Status ?? "").IndexOf(
                        search,
                        StringComparison.OrdinalIgnoreCase) >= 0
                ).ToList();
        }

        private void Search_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (!IsLoaded || !dataAvailable)
            {
                return;
            }

            LoadAssignedStudents();
        }

        private void AuthorizationTimer_Tick(
    object sender,
    EventArgs e)
        {
            if (!IsLoaded)
            {
                authorizationTimer.Stop();
                ResetStudentData();
                return;
            }

            if (!CanViewStudents())
            {
                authorizationTimer.Stop();
                ResetStudentData();

                PageContent.Visibility =
                    Visibility.Collapsed;

                return;
            }

            if (!dataAvailable)
            {
                authorizationTimer.Stop();
                return;
            }

            LoadAssignedStudents();
        }

        private void Refresh_Click(
    object sender,
    RoutedEventArgs e)
        {
            authorizationTimer.Stop();

            LoadAssignedStudents();

            if (dataAvailable && IsLoaded)
            {
                authorizationTimer.Start();
            }
        }

    private void UserControl_Unloaded(
    object sender,
    RoutedEventArgs e)
        {
            authorizationTimer.Stop();

            ResetStudentData();
        }
        private static void LogStudentFailure(
            string operation,
            Exception ex)
        {
            try
            {
                MySqlException mysqlException =
                    ex as MySqlException;

                string errorCode =
                    mysqlException != null
                        ? mysqlException.Number.ToString()
                        : "N/A";

                System.Diagnostics.Trace.TraceError(
                    "[My Students] UTC={0}; " +
                    "Operation={1}; ExceptionType={2}; " +
                    "ErrorCode={3}",
                    DateTime.UtcNow.ToString("o"),
                    operation,
                    ex.GetType().Name,
                    errorCode);

                System.Diagnostics.Trace.Flush();
            }
            catch (Exception)
            {
                // Logging must not interrupt error recovery.
            }
        }
    }
}