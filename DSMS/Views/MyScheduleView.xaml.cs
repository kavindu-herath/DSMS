using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;
using System.Linq;
using System.Windows.Threading;
using System.Threading.Tasks;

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

private bool isLoading;

private int loadVersion;
        private int lifecycleVersion;
private InstructorUser cachedInstructor;

private int cachedUserId;

private int cachedInstructorId;

private bool isRevalidating;

private bool pendingFilterChange;
private bool scheduleRefreshRequired;
        private GridPosition pendingGridPosition;

        private sealed class GridPosition
        {
            public int? BookingId;
            public double PageOffset;
            public double VerticalOffset;
            public double HorizontalOffset;
            public InstructorUser Owner;
            public int UserId;
            public int InstructorId;
        }

        private static ScrollViewer FindGridScrollViewer(DependencyObject parent)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                ScrollViewer viewer = child as ScrollViewer;
                if (viewer != null)
                    return viewer;

                viewer = FindGridScrollViewer(child);
                if (viewer != null)
                    return viewer;
            }
            return null;
        }

        private GridPosition CaptureGridPosition()
        {
            if (!dataAvailable || !CanViewSchedule() ||
                !object.ReferenceEquals(cachedInstructor, Session.CurrentUser) ||
                cachedInstructor.UserId != cachedUserId ||
                cachedInstructor.InstructorId != cachedInstructorId)
                return null;

            Booking selected = dgSchedule.SelectedItem as Booking;
            ScrollViewer viewer = FindGridScrollViewer(dgSchedule);
            return new GridPosition
            {
                BookingId = selected == null ? (int?)null : selected.BookingId,
                PageOffset = scheduleScrollViewer.VerticalOffset,
                VerticalOffset = viewer == null ? 0 : viewer.VerticalOffset,
                HorizontalOffset = viewer == null ? 0 : viewer.HorizontalOffset,
                Owner = cachedInstructor,
                UserId = cachedUserId,
                InstructorId = cachedInstructorId
            };
        }

        private void RestoreGridPosition(GridPosition position, int version)
        {
            if (position == null || !IsLoaded || !dataAvailable ||
                version != loadVersion || !CanViewSchedule() ||
                !object.ReferenceEquals(position.Owner, Session.CurrentUser) ||
                !object.ReferenceEquals(position.Owner, cachedInstructor) ||
                position.UserId != cachedUserId ||
                position.InstructorId != cachedInstructorId)
                return;

            dgSchedule.SelectedItem = position.BookingId.HasValue
                ? dgSchedule.Items.OfType<Booking>().FirstOrDefault(
                    b => b.BookingId == position.BookingId.Value)
                : null;

            UpdateLayout();
            ScrollViewer viewer = FindGridScrollViewer(dgSchedule);
            if (viewer != null)
            {
                viewer.ScrollToVerticalOffset(position.VerticalOffset);
                viewer.ScrollToHorizontalOffset(position.HorizontalOffset);
            }
            scheduleScrollViewer.ScrollToVerticalOffset(position.PageOffset);
        }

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

       private async void UserControl_Loaded(
    object sender,
    RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                return;
            }

            int currentLifecycle = lifecycleVersion;
            authorizationTimer.Stop();

            await LoadAssignedSchedule();

            if (currentLifecycle == lifecycleVersion &&
                dataAvailable && IsLoaded && !isLoading && !isRevalidating)
            {
                authorizationTimer.Start();
            }
        }

        private void UserControl_Unloaded(
    object sender,
    RoutedEventArgs e)
        {
            authorizationTimer.Stop();

            lifecycleVersion++;
            loadVersion++;
            isLoading = false;
            isRevalidating = false;

            ResetScheduleData();
            txtNotice.Text = "Loading assigned lesson schedule...";
        }

        private void ResetScheduleData()
        {
            dataAvailable = false;
            pendingGridPosition = null;
            PageContent.Visibility = Visibility.Collapsed;
            scheduleRefreshRequired = false;
            pendingFilterChange = false;
            cachedInstructor = null;

            cachedUserId = 0;

            cachedInstructorId = 0;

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

        private async Task LoadAssignedSchedule()
        {
            if (isLoading || !IsLoaded)
            {
                return;
            }

            isLoading = true;

            int currentVersion = ++loadVersion;

            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            int userId = instructor == null
                ? 0 : instructor.UserId;

            int instructorId = instructor == null
                ? 0 : instructor.InstructorId;

            GridPosition position = pendingGridPosition ?? CaptureGridPosition();
            ResetScheduleData();

            try
            {
                if (!CanViewSchedule())
                {
                    throw new UnauthorizedAccessException(
                        "Access denied.");
                }


                txtNotice.Text =
                    "Loading assigned lesson schedule...";

                List<Booking> result =
                    await bookingService
                        .GetMyAssignedBookingsAsync();

                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    result.Clear();
                    return;
                }

                if (!CanViewSchedule() ||
                    !object.ReferenceEquals(
                        Session.CurrentUser, instructor) ||
                    instructor.UserId != userId ||
                    instructor.InstructorId != instructorId)
                {
                    result.Clear();

                    throw new UnauthorizedAccessException(
                        "Instructor session has changed.");
                }

                bookings = result;
                cachedInstructor = instructor;

                cachedUserId = userId;

                cachedInstructorId = instructorId;
                dataAvailable = true;

                dpLessonDate.IsEnabled = true;
                cmbLessonType.IsEnabled = true;
                cmbStatus.IsEnabled = true;

                await UpdateSummaryCardsAsync();

                FilterSchedule();
                PageContent.Visibility = Visibility.Visible;
                RestoreGridPosition(position, currentVersion);
            }
            catch (UnauthorizedAccessException ex)
            {
                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return;
                }

                ResetScheduleData();

                LogScheduleFailure(
                    "Authorization", ex);


                txtNotice.Text =
                    "Access denied. An active linked " +
                    "instructor account is required.";
            }
            catch (MySqlException ex)
            {
                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return;
                }

                ResetScheduleData();

                LogScheduleFailure(
                    "DatabaseLoad", ex);

                txtNotice.Text =
                    "Unable to load assigned lessons. " +
                    "Check the database connection " +
                    "and select Refresh / Retry.";
            }
            catch (Exception ex)
            {
                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return;
                }

                ResetScheduleData();

                LogScheduleFailure(
                    "UnexpectedLoad", ex);

                txtNotice.Text =
                    "Unable to load the lesson schedule. " +
                    "Please select Refresh / Retry.";
            }
            finally
            {
                if (currentVersion == loadVersion)
                {
                    isLoading = false;
                }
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

        private async Task<bool> RevalidateCachedScheduleAsync(bool checkDetails = false)
        {
            int currentVersion = loadVersion;

            InstructorUser instructor =
                Session.CurrentUser as InstructorUser;

            int userId = instructor == null
                ? 0 : instructor.UserId;

            int instructorId = instructor == null
                ? 0 : instructor.InstructorId;

            try
            {
                if (!CanViewSchedule() ||
                    !object.ReferenceEquals(
                        cachedInstructor, instructor) ||
                    cachedUserId != userId ||
                    cachedInstructorId != instructorId)
                {
                    throw new UnauthorizedAccessException(
                        "Cached schedule session has changed.");
                }

                bool detailsChanged = false;
                HashSet<int> authorizedIds = null;

                if (checkDetails)
                {
                    detailsChanged = await bookingService
                        .HasAssignedScheduleChangedAsync(bookings);
                }
                else
                {
                    authorizedIds = await bookingService
                        .GetAuthorizedBookingIdsAsync();
                }

                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return false;
                }

                if (!CanViewSchedule() ||
                    !object.ReferenceEquals(
                        Session.CurrentUser, instructor) ||
                    instructor.UserId != userId ||
                    instructor.InstructorId != instructorId)
                {
                    throw new UnauthorizedAccessException();
                }


                HashSet<int> cachedBookingIds =
                    new HashSet<int>(
                        bookings.Select(b => b.BookingId));

                if (bookings.Any(b =>
                        b.InstructorId != instructorId) ||
                    detailsChanged ||
                    (!checkDetails && !cachedBookingIds.SetEquals(authorizedIds)))
                {
                    GridPosition position = CaptureGridPosition();
                    ResetScheduleData();
                    pendingGridPosition = position;

                    scheduleRefreshRequired = true;

                    authorizationTimer.Stop();

                    txtNotice.Text =
                        "Booking schedule has changed. " +
                        "Refreshing schedule...";

                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                if (IsLoaded &&
                    currentVersion == loadVersion)
                {
                    authorizationTimer.Stop();

                    ResetScheduleData();

                    LogScheduleFailure(
                        "ScheduleRevalidation", ex);


                    txtNotice.Text =
                        ex is UnauthorizedAccessException
                        ? "Access denied. Please verify your instructor account."
                        : "Unable to verify schedule permissions. Select Refresh / Retry.";
                }

                return false;
            }
        }




        private async void Filter_Changed(
        object sender,
        SelectionChangedEventArgs e)

        {
            if (!IsLoaded || !dataAvailable)
            {
                return;
            }

            if (isLoading || isRevalidating)
            {
                pendingFilterChange = true;
                return;
            }

            pendingFilterChange = false;

            int currentVersion = loadVersion;
            int currentLifecycle = lifecycleVersion;

            isRevalidating = true;

            authorizationTimer.Stop();

            try
            {
                bool authorized =
                    await RevalidateCachedScheduleAsync();

                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return;
                }

                if (scheduleRefreshRequired)
                {
                    scheduleRefreshRequired = false;

                    await LoadAssignedSchedule();

                    return;
                }

                if (authorized && dataAvailable)
                {
                    pendingFilterChange = false;

                    FilterSchedule();
                }
            }
            finally
            {
                if (currentLifecycle == lifecycleVersion)
                {
                    isRevalidating = false;

                    if (IsLoaded && dataAvailable && !isLoading)
                    {
                        authorizationTimer.Start();
                    }
                }
            }
        }
        private async void AuthorizationTimer_Tick(
        object sender,
        EventArgs e)
        {
            if (!IsLoaded)
            {
                authorizationTimer.Stop();

                lifecycleVersion++;
                loadVersion++;
                isLoading = false;
                isRevalidating = false;

                ResetScheduleData();

                return;
            }

            if (isLoading ||
                isRevalidating ||
                !dataAvailable)
            {
                return;
            }

            int currentVersion = loadVersion;
            int currentLifecycle = lifecycleVersion;

            isRevalidating = true;

            authorizationTimer.Stop();

            try
            {
                bool authorized =
                    await RevalidateCachedScheduleAsync(true);

                if (!IsLoaded ||
                    currentVersion != loadVersion)
                {
                    return;
                }

                if (scheduleRefreshRequired)
                {
                    scheduleRefreshRequired = false;

                    await LoadAssignedSchedule();

                    return;
                }

                if (!authorized)
                {
                    ResetScheduleData();

                    return;
                }

                try
                {
                    await UpdateSummaryCardsAsync();
                }
                catch (Exception ex)
                {
                    LogScheduleFailure(
                        "SummaryRefresh", ex);

                    txtNotice.Text =
                        "Unable to refresh lesson summary. " +
                        "Please select Refresh / Retry.";
                }

                if (pendingFilterChange && dataAvailable)
                {
                    pendingFilterChange = false;
                    FilterSchedule();
                }
            }
            finally
            {
                if (currentLifecycle == lifecycleVersion)
                {
                    isRevalidating = false;

                    if (IsLoaded && dataAvailable && !isLoading)
                    {
                        authorizationTimer.Start();
                    }
                }
            }
        }
        private async void Refresh_Click(
    object sender,
    RoutedEventArgs e)
        {
            if (isLoading || isRevalidating || !IsLoaded)
            {
                return;
            }

            int currentLifecycle = lifecycleVersion;
            authorizationTimer.Stop();

            await LoadAssignedSchedule();

            if (currentLifecycle == lifecycleVersion &&
                dataAvailable && IsLoaded && !isLoading && !isRevalidating)
            {
                authorizationTimer.Start();
            }
        }
        private async Task UpdateSummaryCardsAsync()
        {
            if (!dataAvailable)
            {
                txtToday.Text = "-";
                txtUpcoming.Text = "-";
                txtCompleted.Text = "-";
                txtCancelled.Text = "-";

                return;
            }

            DateTime now =
                await bookingService.GetSriLankaDatabaseTimeAsync();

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
        private void MarkAttendance_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (!CanViewSchedule() ||
                !dataAvailable ||
                isLoading ||
                isRevalidating)
            {
                return;
            }

            Button button = sender as Button;

            if (button == null)
                return;

            Booking selectedBooking =
                button.DataContext as Booking;

            if (selectedBooking == null)
                return;
            Window dialog = new Window
            {
                Title = "Mark Attendance",
                Width = 420,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.NoResize,
                Owner = Window.GetWindow(this),
                Background = System.Windows.Media.Brushes.White
            };

            StackPanel panel = new StackPanel
            {
                Margin = new Thickness(25)
            };

            panel.Children.Add(new TextBlock
            {
                Text = "Attendance Status",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            ComboBox statusCombo = new ComboBox
            {
                Height = 32,
                Margin = new Thickness(0, 0, 0, 18)
            };

            statusCombo.Items.Add("Completed");
            statusCombo.Items.Add("Absent");

            panel.Children.Add(statusCombo);

            panel.Children.Add(new TextBlock
            {
                Text = "Skill Rating",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            ComboBox ratingCombo = new ComboBox
            {
                Height = 32,
                IsEnabled = false,
                Margin = new Thickness(0, 0, 0, 18)
            };

            ratingCombo.Items.Add("Excellent");
            ratingCombo.Items.Add("Good");
            ratingCombo.Items.Add("Needs Improvement");

            panel.Children.Add(ratingCombo);

            panel.Children.Add(new TextBlock
            {
                Text = "Instructor Feedback",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            TextBox feedbackBox = new TextBox
            {
                Height = 85,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsEnabled = false,
                Margin = new Thickness(0, 0, 0, 20)
            };

            panel.Children.Add(feedbackBox);

            statusCombo.SelectionChanged += (s, args) =>
            {
                bool completed =
                    statusCombo.SelectedItem != null &&
                    statusCombo.SelectedItem.ToString() == "Completed";

                ratingCombo.IsEnabled = completed;
                feedbackBox.IsEnabled = completed;

                if (!completed)
                {
                    ratingCombo.SelectedIndex = -1;
                    feedbackBox.Clear();
                }
            };
StackPanel buttonPanel = new StackPanel
{
    Orientation = Orientation.Horizontal,
    HorizontalAlignment = HorizontalAlignment.Right
};

Button saveButton = new Button
{
    Content = "Save Attendance",
    Width = 125,
    Height = 32,
    Margin = new Thickness(0, 0, 10, 0)
};

saveButton.Click += async (s, args) =>
{
    if (!CanViewSchedule() ||
        !dataAvailable ||
        isLoading ||
        isRevalidating)
    {
        MessageBox.Show(
            "Your session or schedule is no longer valid. Please refresh and try again.",
            "Attendance",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return;
    }

    if (statusCombo.SelectedItem == null)
    {
        MessageBox.Show(
            "Please select an attendance status.",
            "Validation",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return;
    }

    string status = statusCombo.SelectedItem.ToString();
    string skillRating = null;
    string feedback = null;

    if (status == "Completed")
    {
        if (ratingCombo.SelectedItem == null)
        {
            MessageBox.Show(
                "Please select a skill rating.",
                "Validation",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        skillRating = ratingCombo.SelectedItem.ToString();
        feedback = feedbackBox.Text.Trim();
    }

    try
    {
        bookingService.UpdateAttendance(
            selectedBooking.BookingId,
            status,
            skillRating,
            feedback);

        dialog.Close();

        MessageBox.Show(
            "Attendance updated successfully.",
            "Success",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        await LoadAssignedSchedule();
    }
    catch (Exception ex)
    {
        MessageBox.Show(
            ex.Message,
            "Unable to Update Attendance",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }
};

        Button closeButton = new Button
        {
            Content = "Close",
            Width = 90,
            Height = 32
        };

        closeButton.Click += (s, args) => dialog.Close();

        buttonPanel.Children.Add(saveButton);
        buttonPanel.Children.Add(closeButton);

        panel.Children.Add(buttonPanel);


            dialog.Content = panel;
            dialog.ShowDialog();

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
