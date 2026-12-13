using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DSMS.Helpers;
using DSMS.Models;
using DSMS.Services;
using MySql.Data.MySqlClient;

namespace DSMS.Views
{
    public partial class TrainingProgressView : UserControl
    {
        private readonly TrainingProgressService service = new TrainingProgressService();
        private readonly DispatcherTimer permissionTimer = new DispatcherTimer();
        private List<Enrollment> enrollments = new List<Enrollment>();
        private List<Booking> lessonHistory = new List<Booking>();
        private User pageUser;
        private bool loading;
        private bool dataAvailable;

        public TrainingProgressView()
        {
            InitializeComponent();
            cmbStudent.DisplayMemberPath = "DisplayName";
            cmbEnrollment.DisplayMemberPath = "DisplayName";
            cmbStudent.SelectionChanged += Student_SelectionChanged;
            cmbEnrollment.SelectionChanged += Enrollment_SelectionChanged;
            txtHistorySearch.TextChanged += (sender, e) => ApplyHistoryFilters();
            cmbLessonType.SelectionChanged += (sender, e) => ApplyHistoryFilters();
            cmbAttendanceStatus.SelectionChanged += (sender, e) => ApplyHistoryFilters();
            dpHistoryDate.SelectedDateChanged += (sender, e) => ApplyHistoryFilters();
            btnClearFilters.Click += ClearFilters_Click;
            btnRefresh.Click += Refresh_Click;
            Unloaded += TrainingProgress_Unloaded;
            permissionTimer.Interval = TimeSpan.FromSeconds(30);
            permissionTimer.Tick += PermissionTimer_Tick;
        }

        private class StudentOption
        {
            public int StudentId { get; set; }
            public string DisplayName { get; set; }
        }

        private class EnrollmentOption
        {
            public int EnrollmentId { get; set; }
            public string DisplayName { get; set; }
        }

        private bool CanViewTrainingProgress()
        {
            User user = Session.CurrentUser;
            if (user == null || pageUser == null ||
                !object.ReferenceEquals(user, pageUser))
                return false;

            string role = user.GetRole();
            if (role == "Instructor")
            {
                InstructorUser instructor = user as InstructorUser;
                return instructor != null && instructor.InstructorId > 0;
            }
            return role == "Admin" || role == "Receptionist";
        }

        private void RequirePageSession()
        {
            if (!CanViewTrainingProgress())
                throw new UnauthorizedAccessException("Access denied.");
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
            {
                PageContent.Visibility = Visibility.Visible;
                return;
            }
            pageUser = Session.CurrentUser;
            PageContent.Visibility = Visibility.Visible;
            RefreshData();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshData();
        }

        // Re-read account permissions and enrollment assignments. If any cached
        // enrollment is no longer accessible, discard ALL cached page data.
        private void ValidateCachedAccess()
        {
            RequirePageSession();
            HashSet<int> allowed = service.GetAccessibleEnrollmentIds();
            RequirePageSession();
            if (enrollments.Any(x => !allowed.Contains(x.EnrollmentId)))
                throw new UnauthorizedAccessException("Enrollment access has changed.");
        }

        private void PermissionTimer_Tick(object sender, EventArgs e)
        {
            if (loading || !dataAvailable)
                return;
            try
            {
                EnrollmentOption selected = cmbEnrollment.SelectedItem as EnrollmentOption;
                if (selected == null)
                    ValidateCachedAccess();
                else
                    LoadTrainingProgress(selected.EnrollmentId);
            }
            catch (Exception ex)
            {
                HandleFailure("Permission check", ex);
            }
        }

        // Refresh the entire page; preserve selections only if still authorized.
        // On any failure, leave the page empty and Refresh / Retry available.
        private void RefreshData()
        {
            if (loading)
                return;

            StudentOption oldStudent = cmbStudent.SelectedItem as StudentOption;
            EnrollmentOption oldEnrollment = cmbEnrollment.SelectedItem as EnrollmentOption;
            int? studentId = oldStudent == null ? (int?)null : oldStudent.StudentId;
            int? enrollmentId = oldEnrollment == null ? (int?)null : oldEnrollment.EnrollmentId;

            loading = true;
            permissionTimer.Stop();
            btnRefresh.IsEnabled = false;
            try
            {
                ClearCachedData();
                txtNotice.Text = "Loading training progress...";
                RequirePageSession();
                enrollments = service.GetEnrollments();
                ValidateCachedAccess();

                List<StudentOption> students = enrollments
                    .GroupBy(x => x.StudentId)
                    .Select(g => new StudentOption
                    {
                        StudentId = g.Key,
                        DisplayName = g.First().StudentName + " (ID: " + g.Key + ")"
                    })
                    .OrderBy(x => x.DisplayName)
                    .ToList();

                cmbStudent.ItemsSource = students;
                cmbStudent.IsEnabled = students.Count > 0;
                dataAvailable = true;
                txtNotice.Text = students.Count > 0
                    ? "Select a student and course enrollment."
                    : "No accessible student enrollments found.";

                if (studentId.HasValue)
                {
                    StudentOption restored = students.FirstOrDefault(x => x.StudentId == studentId.Value);
                    if (restored != null)
                    {
                        cmbStudent.SelectedItem = restored;
                        List<EnrollmentOption> options = PopulateEnrollments(restored.StudentId);
                        if (enrollmentId.HasValue)
                        {
                            EnrollmentOption selected = options.FirstOrDefault(x => x.EnrollmentId == enrollmentId.Value);
                            if (selected != null)
                            {
                                cmbEnrollment.SelectedItem = selected;
                                LoadTrainingProgress(selected.EnrollmentId);
                            }
                        }
                    }
                }
                permissionTimer.Start();
            }
            catch (Exception ex)
            {
                HandleFailure("Refresh", ex);
            }
            finally
            {
                loading = false;
                btnRefresh.IsEnabled = CanViewTrainingProgress();
            }
        }

        private List<EnrollmentOption> PopulateEnrollments(int studentId)
        {
            List<EnrollmentOption> options = enrollments
                .Where(x => x.StudentId == studentId)
                .OrderByDescending(x => x.EnrollmentId)
                .Select(x => new EnrollmentOption
                {
                    EnrollmentId = x.EnrollmentId,
                    DisplayName = x.PackageName + " - " + x.Status + " (ID: " + x.EnrollmentId + ")"
                })
                .ToList();

            cmbEnrollment.ItemsSource = options;
            cmbEnrollment.IsEnabled = options.Count > 0;
            txtNotice.Text = options.Count > 0
                ? "Select a course enrollment."
                : "No accessible course enrollments found.";
            return options;
        }

        private void Student_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || !dataAvailable)
                return;
            loading = true;
            try
            {
                ClearProgress();
                cmbEnrollment.ItemsSource = null;
                cmbEnrollment.IsEnabled = false;
                ValidateCachedAccess();

                StudentOption student = cmbStudent.SelectedItem as StudentOption;
                if (student == null)
                    txtNotice.Text = "Select a student.";
                else
                    PopulateEnrollments(student.StudentId);
            }
            catch (Exception ex)
            {
                HandleFailure("Student selection", ex);
            }
            finally
            {
                loading = false;
            }
        }

        private void Enrollment_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (loading || !dataAvailable)
                return;
            loading = true;
            try
            {
                ClearProgress();
                ValidateCachedAccess();
                EnrollmentOption selected = cmbEnrollment.SelectedItem as EnrollmentOption;
                if (selected == null)
                    txtNotice.Text = "Select a course enrollment.";
                else
                    LoadTrainingProgress(selected.EnrollmentId);
            }
            catch (Exception ex)
            {
                HandleFailure("Enrollment selection", ex);
            }
            finally
            {
                loading = false;
            }
        }

        // Summary and history are read together in one consistent transaction.
        private void LoadTrainingProgress(int enrollmentId)
        {
            RequirePageSession();
            TrainingProgressService.ProgressSnapshot snapshot = service.GetSnapshot(enrollmentId);
            ValidateCachedAccess();
            TrainingProgress progress = snapshot.Progress;

            txtTotalLessons.Text = progress.TotalLessons.ToString();
            txtCompletedLessons.Text = progress.CompletedLessons.ToString();
            txtRemainingLessons.Text = progress.RemainingLessons.ToString();
            txtProgress.Text = progress.OverallProgress.ToString("0.##") + "%";
            txtTheoryProgress.Text = progress.CompletedTheoryLessons + " / " +
                progress.RequiredTheoryLessons + " Completed (" +
                progress.TheoryProgress.ToString("0.##") + "%)";
            pbTheory.Value = progress.TheoryProgress;
            txtPracticalProgress.Text = progress.CompletedPracticalLessons + " / " +
                progress.RequiredPracticalLessons + " Completed (" +
                progress.PracticalProgress.ToString("0.##") + "%)";
            pbPractical.Value = progress.PracticalProgress;

            lessonHistory = snapshot.History;
            HistoryFilters.IsEnabled = true;
            RenderHistoryFilters();

            txtNotice.Text = "Scheduled: " + progress.ScheduledLessons +
                " | Absent: " + progress.AbsentLessons +
                " | Cancelled: " + progress.CancelledLessons;
            if (pageUser.GetRole() == "Instructor")
                txtNotice.Text += " | Summary: full enrollment. History: your assigned lessons only.";
            if (lessonHistory.Count == 0)
                txtNotice.Text += " | No lesson history found.";
        }

        private void ApplyHistoryFilters()
        {
            if (loading || !dataAvailable || !HistoryFilters.IsEnabled)
                return;
            try
            {
                RequirePageSession();
                EnrollmentOption selected = cmbEnrollment.SelectedItem as EnrollmentOption;
                // An instructor may lose a single booking assignment while retaining
                // access to the enrollment. Reload the scoped snapshot before filtering.
                if (pageUser.GetRole() == "Instructor" && selected != null)
                    LoadTrainingProgress(selected.EnrollmentId);
                else
                {
                    ValidateCachedAccess();
                    RenderHistoryFilters();
                }
            }
            catch (Exception ex)
            {
                HandleFailure("History filters", ex);
            }
        }

        // Rendering only; callers have already validated database permissions.
        private void RenderHistoryFilters()
        {
            string search = txtHistorySearch.Text.Trim();
            ComboBoxItem typeItem = cmbLessonType.SelectedItem as ComboBoxItem;
            ComboBoxItem statusItem = cmbAttendanceStatus.SelectedItem as ComboBoxItem;
            string lessonType = typeItem == null ? "All Types" : Convert.ToString(typeItem.Content);
            string status = statusItem == null ? "All Statuses" : Convert.ToString(statusItem.Content);
            DateTime? date = dpHistoryDate.SelectedDate;
            IEnumerable<Booking> filtered = lessonHistory;

            if (!string.IsNullOrWhiteSpace(search))
                filtered = filtered.Where(x => ContainsText(x.InstructorName, search) ||
                    ContainsText(x.SkillRating, search) || ContainsText(x.Feedback, search) ||
                    ContainsText(x.LessonType, search) || ContainsText(x.Status, search));
            if (lessonType != "All Types")
                filtered = filtered.Where(x => x.LessonType == lessonType);
            if (status != "All Statuses")
                filtered = filtered.Where(x => x.Status == status);
            if (date.HasValue)
                filtered = filtered.Where(x => x.BookingDate.Date == date.Value.Date);

            List<Booking> results = filtered.OrderByDescending(x => x.BookingDate)
                .ThenByDescending(x => x.StartTime).ThenByDescending(x => x.BookingId).ToList();
            dgLessonHistory.ItemsSource = results;
            txtHistoryCount.Text = results.Count + " of " + lessonHistory.Count + " lessons";
        }

        private static bool ContainsText(string value, string search)
        {
            return !string.IsNullOrEmpty(value) &&
                value.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ResetFilters()
        {
            txtHistorySearch.Clear();
            cmbLessonType.SelectedIndex = 0;
            cmbAttendanceStatus.SelectedIndex = 0;
            dpHistoryDate.SelectedDate = null;
        }

        private void ClearFilters_Click(object sender, RoutedEventArgs e)
        {
            if (loading || !dataAvailable)
                return;
            loading = true;
            try { ResetFilters(); }
            finally { loading = false; }
            ApplyHistoryFilters();
        }

        private void ClearProgress()
        {
            txtTotalLessons.Text = "—";
            txtCompletedLessons.Text = "—";
            txtRemainingLessons.Text = "—";
            txtProgress.Text = "—";
            txtTheoryProgress.Text = "—";
            txtPracticalProgress.Text = "—";
            pbTheory.Value = 0;
            pbPractical.Value = 0;
            HistoryFilters.IsEnabled = false;
            dgLessonHistory.ItemsSource = null;
            lessonHistory.Clear();
            txtHistoryCount.Text = "—";
        }

        // Call with loading = true to suppress selection/filter events.
        private void ClearCachedData()
        {
            dataAvailable = false;
            cmbStudent.IsEnabled = false;
            cmbEnrollment.IsEnabled = false;
            cmbStudent.ItemsSource = null;
            cmbEnrollment.ItemsSource = null;
            enrollments.Clear();
            ClearProgress();
            ResetFilters();
        }

        private void HandleFailure(string operation, Exception ex)
        {
            bool previousLoading = loading;
            loading = true;
            try
            {
                permissionTimer.Stop();
                ClearCachedData();
                if (ex is UnauthorizedAccessException)
                {
                    txtNotice.Text = CanViewTrainingProgress()
                        ? "Access denied or permissions changed. Cached records cleared. Use Refresh / Retry to check current access."
                        : "Session unavailable. Please sign in again.";
                }
                else
                {
                    txtNotice.Text = "Unable to load or verify training progress. Cached records cleared. Check the database and select Refresh / Retry.";
                }
                btnRefresh.IsEnabled = CanViewTrainingProgress();
                LogFailure(operation, ex);
            }
            finally { loading = previousLoading; }
        }

        private static void LogFailure(string operation, Exception ex)
        {
            // No connection strings, SQL, credentials or student details in logs.
            // Logging errors must not interrupt failure recovery.
            try
            {
                MySqlException mysql = ex as MySqlException;
                string code = mysql == null ? "HResult=" + ex.HResult : "MySQL=" + mysql.Number;
                System.Diagnostics.Trace.WriteLine("TrainingProgress | " + operation +
                    " | " + ex.GetType().Name + " | " + code);
            }
            catch { }
        }

        private void TrainingProgress_Unloaded(object sender, RoutedEventArgs e)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;
            permissionTimer.Stop();
            loading = true;
            try
            {
                pageUser = null;
                ClearCachedData();
                txtNotice.Text = "Select Refresh / Retry to load training progress.";
                PageContent.Visibility = Visibility.Collapsed;
                btnRefresh.IsEnabled = false;
            }
            finally { loading = false; }
        }
    }
}
