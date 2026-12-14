using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;
using System.Linq;
using System.Windows.Threading;

namespace DSMS.Views
{
    public partial class MyScheduleView : UserControl
    {
        private readonly BookingService bookingService =
            new BookingService();

        private List<Booking> bookings =
            new List<Booking>();

        private bool dataAvailable;
        private readonly DispatcherTimer authorizationTimer =
    new DispatcherTimer();

private bool isRevalidating;

        public MyScheduleView()
        {
            InitializeComponent();

            authorizationTimer.Interval =
                TimeSpan.FromSeconds(10);

            authorizationTimer.Tick +=
                AuthorizationTimer_Tick;
        }

        private bool CanViewSchedule()
        {
            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            return instructor != null &&
                   instructor.GetRole() == "Instructor" &&
                   instructor.UserId > 0 &&
                   instructor.InstructorId > 0;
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

            LoadAssignedSchedule();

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

            ResetScheduleData();
        }

        private void ResetScheduleData()
        {
            dataAvailable = false;

            bookings.Clear();

            dgSchedule.ItemsSource = null;

            txtToday.Text = "-";
            txtUpcoming.Text = "-";
            txtCompleted.Text = "-";
            txtCancelled.Text = "-";

            dpLessonDate.IsEnabled = false;
            cmbLessonType.IsEnabled = false;
            cmbStatus.IsEnabled = false;
        }

        private void LoadAssignedSchedule()
        {
            ResetScheduleData();

            try
            {
                if (!CanViewSchedule())
                {
                    throw new UnauthorizedAccessException(
                        "Access denied.");
                }

                PageContent.Visibility =
                    Visibility.Visible;

                txtNotice.Text =
                    "Loading assigned lesson schedule...";

                bookings =
                    bookingService.GetMyAssignedBookings();

                dgSchedule.ItemsSource = bookings;

                dataAvailable = true;

                dpLessonDate.IsEnabled = true;
                cmbLessonType.IsEnabled = true;
                cmbStatus.IsEnabled = true;

                UpdateSummaryCards();

                FilterSchedule();
            }
            catch (UnauthorizedAccessException ex)
            {
                ResetScheduleData();

                LogScheduleFailure(
                    "Authorization", ex);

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
                ResetScheduleData();

                LogScheduleFailure(
                    "DatabaseLoad", ex);

                txtNotice.Text =
                    "Unable to load assigned lessons. " +
                    "Check the database connection and reopen this page.";
            }
            catch (Exception ex)
            {
                ResetScheduleData();

                LogScheduleFailure(
                    "UnexpectedLoad", ex);

                txtNotice.Text =
                    "Unable to load the lesson schedule. " +
                    "Please try again.";
            }
        }

        private void FilterSchedule()
        {
            if (!dataAvailable || !IsLoaded)
            {
                return;
            }

            DateTime? selectedDate =
                dpLessonDate.SelectedDate;

            ComboBoxItem typeItem =
                cmbLessonType.SelectedItem as ComboBoxItem;

            ComboBoxItem statusItem =
                cmbStatus.SelectedItem as ComboBoxItem;

            string lessonType =
                typeItem == null
                ? "All types"
                : Convert.ToString(typeItem.Content);

            string status =
                statusItem == null
                ? "All statuses"
                : Convert.ToString(statusItem.Content);

            var filtered = bookings.Where(b =>
                (!selectedDate.HasValue ||
                    b.BookingDate.Date ==
                    selectedDate.Value.Date) &&

                (lessonType == "All types" ||
                    b.LessonType == lessonType) &&

                (status == "All statuses" ||
                    b.Status == status)
            ).ToList();

            dgSchedule.ItemsSource = filtered;

            txtNotice.Text =
                filtered.Count == 0
                ? "No lessons match the selected filters."
                : filtered.Count + " lesson(s) found.";
        }

        private void Filter_Changed(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (!IsLoaded || !dataAvailable)
            {
                return;
            }

            LoadAssignedSchedule();
        }

        private void AuthorizationTimer_Tick(
    object sender,
    EventArgs e)
        {
            if (!IsLoaded)
            {
                authorizationTimer.Stop();
                ResetScheduleData();
                return;
            }

            if (isRevalidating)
            {
                return;
            }

            isRevalidating = true;
            authorizationTimer.Stop();

            try
            {
                LoadAssignedSchedule();
            }
            finally
            {
                isRevalidating = false;

                if (dataAvailable && IsLoaded)
                {
                    authorizationTimer.Start();
                }
            }
        }
        private void Refresh_Click(
    object sender,
    RoutedEventArgs e)
        {
            authorizationTimer.Stop();

            LoadAssignedSchedule();

            if (dataAvailable && IsLoaded)
            {
                authorizationTimer.Start();
            }
        }
        private void UpdateSummaryCards()
        {
            if (!dataAvailable)
            {
                txtToday.Text = "-";
                txtUpcoming.Text = "-";
                txtCompleted.Text = "-";
                txtCancelled.Text = "-";

                return;
            }

            DateTime now = DateTime.Now;
            DateTime today = now.Date;

            txtToday.Text =
                bookings.Count(b =>
                    b.BookingDate.Date == today &&
                    b.Status != "Cancelled")
                .ToString();

            txtUpcoming.Text =
                bookings.Count(b =>
                    b.Status == "Scheduled" &&
                    b.BookingDate.Date.Add(b.StartTime) > now)
                .ToString();

            txtCompleted.Text =
                bookings.Count(b =>
                    b.Status == "Completed")
                .ToString();

            txtCancelled.Text =
                bookings.Count(b =>
                    b.Status == "Cancelled")
                .ToString();
        }
        private static void LogScheduleFailure(
            string operation,
            Exception ex)
        {
            try
            {
                MySqlException mysqlException =
                    ex as MySqlException;

                string errorCode =
                    mysqlException == null
                    ? "-"
                    : mysqlException.Number.ToString();

                System.Diagnostics.Trace.TraceError(
                    "MySchedule: UTC={0}; " +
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