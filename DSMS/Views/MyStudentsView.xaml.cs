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
        private int upcomingStudentCount;

        public MyStudentsView()
        {
            InitializeComponent();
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
                return;

            LoadAssignedStudents();
        }

        private void ResetStudentData()
        {
            dataAvailable = false;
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

                students =
                    studentService.GetMyAssignedStudents();
                upcomingStudentCount =
                    studentService.GetMyUpcomingStudentCount();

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
                students.Count(s =>
                    s.Status == "Active").ToString();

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
            if (!dataAvailable)
                return;

            FilterStudents();
        }

        private void Refresh_Click(
            object sender,
            RoutedEventArgs e)
        {
            LoadAssignedStudents();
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